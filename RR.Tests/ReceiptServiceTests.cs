using HttpExceptions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RR.Common.Models;
using RR.Common.Models.Enums;
using RR.Data;
using RR.Data.DataBaseObjects;
using RR.Data.Repository;
using RR.Service.Services;

namespace RR.Tests;

public class ReceiptServiceTests
{
    [Test]
    public async Task UpdateAnalyzedReceipt_PersistsEditsWithoutChangingSharedRecordsOrOriginalAnalysis()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        int receiptId;
        int otherReceiptId;
        Receipt original;
        var analysis = await DocumentIntelligenceServiceTests.ReadRealAnalysisAsync();
        var originalVendorName = analysis.Receipt.Vendor.Name;
        var originalProductName = analysis.Receipt.Items[0].Name;
        await using (var context = new ApplicationDbContext(options))
        {
            await context.Database.EnsureCreatedAsync();
            await DocumentIntelligenceServiceTests.SeedTestUserAsync(context);
            var service = CreateService(context);
            original = await service.CreateReceiptFromAnalysisAsync(analysis, null);
            receiptId = original.Id!.Value;
            var first = await context.Receipts.Include(r => r.Items).SingleAsync();
            var firstItem = first.Items.Single(item => item.Id == original.Items[0].Id);
            var other = new ReceiptDBO
            {
                VendorId = first.VendorId,
                Items = [new ReceiptItemDBO
                {
                    ProductId = firstItem.ProductId, Quantity = 1,
                    Measurement = Measurement.pieces, PricePerQuantity = 2
                }]
            };
            await context.Receipts.AddAsync(other);
            await context.SaveChangesAsync();
            otherReceiptId = other.Id;
        }

        var firstItemId = original.Items[0].Id;
        var updatedReceipt = new Receipt
        {
            Id = receiptId,
            Vendor = new Vendor
            {
                Name = "Updated shop",
                Address = new Address { City = "Town", StreetAddress = "Main Street", PostalCode = "1234" },
                VendorHQ = new VendorHQ
                {
                    Name = "HQ",
                    TaxNumber = "123",
                    Address = new Address { City = "Capital", StreetAddress = "HQ Street" }
                }
            },
            TransactionDateTime = new DateTime(2026, 12, 13, 14, 30, 0),
            Items =
            [
                new ReceiptItem { Id = firstItemId, Name = "Oat milk", OriginalRecognizedName = "MILK OCR", Quantity = 2, Measurement = Measurement.liters, PricePerQuantity = 4 },
                new ReceiptItem { Name = "Apple", OriginalRecognizedName = "APPLE OCR", Quantity = 3, Measurement = Measurement.pieces, PricePerQuantity = 1 }
            ]
        };
        await using (var context = new ApplicationDbContext(options))
        {
            var result = await CreateService(context).UpdateReceiptAsync(receiptId, updatedReceipt);
            Assert.That(result.Id, Is.EqualTo(receiptId));
            Assert.That(result.Items[0].Id, Is.EqualTo(firstItemId));
            Assert.That(result.Items[1].Id, Is.GreaterThan(0));
        }
        await using (var context = new ApplicationDbContext(options))
        {
            updatedReceipt.Items[1].Quantity = 4;
            await CreateService(context).UpdateReceiptAsync(receiptId, updatedReceipt);
        }
        await using (var context = new ApplicationDbContext(options))
        {
            var saved = await context.Receipts.Include(r => r.Vendor).ThenInclude(v => v.Address)
                .Include(r => r.Vendor).ThenInclude(v => v.HQ).ThenInclude(h => h!.Address)
                .Include(r => r.Items).ThenInclude(i => i.Product).SingleAsync(r => r.Id == receiptId);
            Assert.That(saved.OriginalAnalysisResponse, Is.EqualTo(analysis.OriginalResponse));
            Assert.That(saved.Vendor.Name, Is.EqualTo("Updated shop"));
            Assert.That(saved.Vendor.Address!.StreetAddress, Is.EqualTo("Main Street"));
            Assert.That(saved.Vendor.HQ!.TaxNumber, Is.EqualTo("123"));
            Assert.That(saved.Vendor.HQ.Address!.City, Is.EqualTo("Capital"));
            Assert.That(saved.TransactionDateTime, Is.EqualTo(updatedReceipt.TransactionDateTime));
            Assert.That(saved.Items.Select(i => i.Product.Name), Is.EquivalentTo(new[] { "Oat milk", "Apple" }));
            Assert.That(saved.Items.Single(i => i.Product.Name == "Apple").Quantity, Is.EqualTo(4));
            var milk = saved.Items.Single(i => i.Id == firstItemId);
            Assert.That(milk.OriginalRecognizedName, Is.EqualTo("MILK OCR"));
            Assert.That(milk.Quantity, Is.EqualTo(2));
            Assert.That(milk.Measurement, Is.EqualTo(Measurement.liters));
            Assert.That(milk.PricePerQuantity, Is.EqualTo(4));
            Assert.That(await context.ReceiptItems.CountAsync(i => i.ReceiptId == receiptId), Is.EqualTo(2));
            var other = await context.Receipts.Include(r => r.Vendor).Include(r => r.Items)
                .ThenInclude(i => i.Product).SingleAsync(r => r.Id == otherReceiptId);
            Assert.That(other.Vendor.Name, Is.EqualTo(originalVendorName));
            Assert.That(other.Items.Single().Product.Name, Is.EqualTo(originalProductName));
        }
    }

    [Test]
    public async Task UpdateAnalyzedReceipt_RejectsInvalidIdsWithoutChangingData()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync();
        await DocumentIntelligenceServiceTests.SeedTestUserAsync(context);
        var service = CreateService(context);
        var analysis = await DocumentIntelligenceServiceTests.ReadRealAnalysisAsync();
        var originalVendorName = analysis.Receipt.Vendor.Name;
        var originalItemCount = analysis.Receipt.Items.Count;
        var receipt = await service.CreateReceiptFromAnalysisAsync(analysis, null);
        var id = receipt.Id!.Value;
        receipt.Vendor.Name = "Must not save";
        receipt.Items.Add(new ReceiptItem
        {
            Id = receipt.Items[0].Id, Name = "Duplicate", Quantity = 1, Measurement = Measurement.pieces, PricePerQuantity = 1
        });
        await Assert.ThrowsAsync<BadRequestException>(async () => await service.UpdateReceiptAsync(id, receipt));
        receipt.Items.RemoveAt(1);
        receipt.Items[0].Id = 99999;
        await Assert.ThrowsAsync<BadRequestException>(async () => await service.UpdateReceiptAsync(id, receipt));
        receipt.Items[0].Id = null;
        receipt.Items[0].Quantity = -1;
        await Assert.ThrowsAsync<BadRequestException>(async () => await service.UpdateReceiptAsync(id, receipt));
        await Assert.ThrowsAsync<NotFoundException>(async () => await service.UpdateReceiptAsync(99999, new Receipt
        {
            Vendor = new Vendor { Name = "Shop" }
        }));
        await using var fresh = new ApplicationDbContext(options);
        var saved = await fresh.Receipts.Include(r => r.Vendor).Include(r => r.Items).SingleAsync();
        Assert.That(saved.Vendor.Name, Is.EqualTo(originalVendorName));
        Assert.That(saved.Items, Has.Count.EqualTo(originalItemCount));
        Assert.That(saved.OriginalAnalysisResponse, Is.EqualTo(analysis.OriginalResponse));
    }

    [Test]
    public async Task ManualReceipt_CreatesThenUpdatesTheSameReceiptWithoutAnalysis()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        var receipt = (await DocumentIntelligenceServiceTests.ReadRealAnalysisAsync()).Receipt;
        receipt.Vendor.VendorHQ = new VendorHQ { Name = "Head office", TaxNumber = "123" };
        var expectedNames = receipt.Items.Select(item => item.Name).ToList();
        await using (var context = new ApplicationDbContext(options))
        {
            await context.Database.EnsureCreatedAsync();
            await DocumentIntelligenceServiceTests.SeedTestUserAsync(context);
            await CreateService(context).CreateReceiptAsync(receipt, CancellationToken.None);
            Assert.That(receipt.Id, Is.GreaterThan(0));
            Assert.That(receipt.Items[0].Id, Is.GreaterThan(0));
            Assert.That(receipt.Items[0].OriginalRecognizedName, Is.Null);
        }

        var receiptId = receipt.Id!.Value;
        var itemId = receipt.Items[0].Id;
        receipt.Vendor.Name = "Edited shop";
        receipt.Items[0].Quantity = 4;
        receipt.Items.Add(new ReceiptItem { Name = "Milk", Quantity = 1, Measurement = Measurement.liters, PricePerQuantity = 2 });
        expectedNames.Add("Milk");
        await using (var context = new ApplicationDbContext(options))
        {
            await CreateService(context).UpdateReceiptAsync(receiptId, receipt);
            Assert.That(receipt.Items[0].Id, Is.EqualTo(itemId));
            Assert.That(receipt.Items[^1].Id, Is.GreaterThan(0));
        }

        await using (var context = new ApplicationDbContext(options))
        {
            Assert.That(await context.Receipts.CountAsync(), Is.EqualTo(1));
            var saved = await context.Receipts.Include(r => r.Vendor).ThenInclude(v => v.HQ)
                .Include(r => r.Items).ThenInclude(i => i.Product).SingleAsync();
            Assert.That(saved.OriginalAnalysisResponse, Is.Null);
            Assert.That(saved.Vendor.Name, Is.EqualTo("Edited shop"));
            Assert.That(saved.Vendor.HQ!.TaxNumber, Is.EqualTo("123"));
            Assert.That(saved.Items.Single(i => i.Id == itemId).Quantity, Is.EqualTo(4));
            Assert.That(saved.Items.Select(i => i.Product.Name), Is.EquivalentTo(expectedNames));
        }
    }

    [Test]
    public async Task ManualReceipt_RejectsInvalidInputAndOtherUsersCannotUpdate()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync();
        await DocumentIntelligenceServiceTests.SeedTestUserAsync(context);
        var service = CreateService(context);
        var receipt = (await DocumentIntelligenceServiceTests.ReadRealAnalysisAsync()).Receipt;
        receipt.Items[0].Quantity = -1;
        await Assert.ThrowsAsync<BadRequestException>(async () => await service.CreateReceiptAsync(receipt, CancellationToken.None));
        receipt.Items[0].Quantity = 1;
        receipt.Items[0].Id = 1;
        await Assert.ThrowsAsync<BadRequestException>(async () => await service.CreateReceiptAsync(receipt, CancellationToken.None));
        Assert.That(await context.Receipts.CountAsync(), Is.Zero);

        receipt.Items[0].Id = null;
        await service.CreateReceiptAsync(receipt, CancellationToken.None);
        var saved = await context.Receipts.SingleAsync();
        await Assert.ThrowsAsync<NotFoundException>(async () => await CreateService(context, 2).UpdateReceiptAsync(saved.Id, receipt));
    }

    [Test]
    public async Task History_IsPagedAndIsolatedByOwner_WhileProductsRemainUnowned()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync();
        await DocumentIntelligenceServiceTests.SeedTestUserAsync(context);
        context.Users.Add(new UserDBO { Id = "other-user", ShortId = 2, UserName = "other-user" });
        await context.SaveChangesAsync();

        var owner = CreateService(context);
        var other = CreateService(context, 2);
        var ids = new List<int>();
        for (var index = 0; index < 12; index++)
        {
            var receipt = await owner.CreateReceiptAsync(new Receipt
            {
                Vendor = new Vendor { Name = $"Shop {index}" },
                Items = [new ReceiptItem { Name = $"Item {index}", Quantity = 1, Measurement = Measurement.pieces, PricePerQuantity = 2 }]
            }, CancellationToken.None);
            ids.Add(receipt.Id!.Value);
        }
        var otherReceipt = await other.CreateReceiptAsync(new Receipt { Vendor = new Vendor { Name = "Private" } }, CancellationToken.None);

        var first = await owner.GetReceiptsAsync(null);
        Assert.That(first.Receipts.Select(r => r.Id), Is.EqualTo(ids.AsEnumerable().Reverse().Take(10)));
        Assert.That(first.NextCursor, Is.EqualTo(first.Receipts[^1].Id));
        Assert.That(first.Receipts[0].Vendor.Name, Is.EqualTo("Shop 11"));
        Assert.That(first.Receipts[0].Vendor.Address, Is.Null);
        Assert.That(first.Receipts[0].Items.Single().Name, Is.EqualTo("Item 11"));

        await owner.CreateReceiptAsync(new Receipt { Vendor = new Vendor { Name = "New" } }, CancellationToken.None);
        var second = await owner.GetReceiptsAsync(first.NextCursor);
        Assert.That(second.Receipts.Select(r => r.Id), Is.EqualTo(ids.AsEnumerable().Reverse().Skip(10)));
        Assert.That(second.NextCursor, Is.Null);
        Assert.That((await other.GetReceiptsAsync(null)).Receipts.Select(r => r.Id), Is.EqualTo(new[] { otherReceipt.Id }));
        await Assert.ThrowsAsync<NotFoundException>(async () => await owner.UpdateReceiptAsync(otherReceipt.Id!.Value, otherReceipt));
        await Assert.ThrowsAsync<BadRequestException>(async () => await owner.GetReceiptsAsync(0));
        Assert.That(await context.Products.AllAsync(product => product.UserShortId == null && product.GroupId == null), Is.True);
    }

    [Test]
    public async Task DeleteReceipt_RemovesOwnedReceiptAndItemsButPreservesSharedRecords()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        int receiptId, otherId, vendorId, productId;
        await using (var context = new ApplicationDbContext(options))
        {
            await context.Database.EnsureCreatedAsync();
            await DocumentIntelligenceServiceTests.SeedTestUserAsync(context);
            context.Users.Add(new UserDBO { Id = "other-user", ShortId = 2, UserName = "other-user" });
            await context.SaveChangesAsync();
            var receipt = await CreateService(context).CreateReceiptFromAnalysisAsync(
                await DocumentIntelligenceServiceTests.ReadRealAnalysisAsync(), null);
            receiptId = receipt.Id!.Value;
            var saved = await context.Receipts.Include(r => r.Items).SingleAsync();
            vendorId = saved.VendorId;
            productId = saved.Items[0].ProductId;
            var other = new ReceiptDBO
            {
                UserShortId = 2,
                VendorId = vendorId,
                Items = [new ReceiptItemDBO
                {
                    ProductId = productId, Quantity = 1, Measurement = Measurement.pieces, PricePerQuantity = 2
                }]
            };
            context.Receipts.Add(other);
            await context.SaveChangesAsync();
            otherId = other.Id;
        }

        await using (var context = new ApplicationDbContext(options))
        {
            await Assert.ThrowsAsync<NotFoundException>(async () => await CreateService(context, 2).DeleteReceiptAsync(receiptId));
            await Assert.ThrowsAsync<BadRequestException>(async () => await CreateService(context).DeleteReceiptAsync(0));
            Assert.That(await context.ReceiptItems.AnyAsync(i => i.ReceiptId == receiptId), Is.True);
            await CreateService(context).DeleteReceiptAsync(receiptId);
            await Assert.ThrowsAsync<NotFoundException>(async () => await CreateService(context).DeleteReceiptAsync(receiptId));
        }

        await using (var context = new ApplicationDbContext(options))
        {
            Assert.That(await context.Receipts.AnyAsync(r => r.Id == receiptId), Is.False);
            Assert.That(await context.ReceiptItems.AnyAsync(i => i.ReceiptId == receiptId), Is.False);
            Assert.That(await context.Receipts.AnyAsync(r => r.Id == otherId), Is.True);
            Assert.That(await context.ReceiptItems.AnyAsync(i => i.ReceiptId == otherId && i.ProductId == productId), Is.True);
            Assert.That(await context.Products.AnyAsync(p => p.Id == productId), Is.True);
            Assert.That(await context.Vendors.AnyAsync(v => v.Id == vendorId), Is.True);
        }
    }

    static ReceiptService CreateService(ApplicationDbContext context, int userId = 1)
    {
        var security = new DocumentIntelligenceServiceTests.TestSecurityService(userId);
        return new ReceiptService(new ProductService(new ProductRepository(context), security),
            new ReceiptRepository(context), security, null, null, null, null);
    }
}
