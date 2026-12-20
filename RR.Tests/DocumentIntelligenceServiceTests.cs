using Microsoft.Extensions.Configuration;
using RR.Service.Services;
using RR.Settings;
using Azure;
using Azure.AI.FormRecognizer.DocumentAnalysis;
using Azure.Core.Pipeline;
using HttpExceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using RR.Data;
using RR.Data.Repository;
using RR.Data.DataBaseObjects;
using RR.Common.Interfaces;
using RR.Common.IntermediateModels;
using RR.Service.Interfaces;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace RR.Tests;

public class DocumentIntelligenceServiceTests
{
    [Test]
    [Explicit("Sends a sample image to Azure and requires local Azure configuration.")]
    public async Task ExtractReceiptDataFromImageAsync_ShouldReturnResult()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(TestContext.CurrentContext.TestDirectory)
            .AddJsonFile("appsettings.secrets.json")
            .Build();
        var azureSettings = configuration.GetSection("AzureDocumentIntelligenceAPI").Get<AzureDocumentIntelligenceAPISettings>();
        var client = new DocumentAnalysisClient(new Uri(azureSettings!.Endpoint), new AzureKeyCredential(azureSettings.ApiKey));
        var imagePath = Path.Combine(TestContext.CurrentContext.TestDirectory, "SampleImages", "IMG_20250729_202516.jpg");
        await using var image = File.OpenRead(imagePath);
        var fixturePath = RealFixturePath();
        var result = await CaptureResponseAsync(client, image, fixturePath);

        Assert.That(result, Is.Not.Empty);
        TestContext.Progress.WriteLine($"Saved the Azure response to {fixturePath}");
    }

    [TestCase("image/png")]
    [TestCase("image/jpeg")]
    public async Task AnalyzeImage_SendsBytesDirectlyAndPersistsReceiptAndOriginalResponse(string contentType)
    {
        var response = await ReadRealResponseAsync();
        using var json = JsonDocument.Parse(response);
        var fields = json.RootElement.GetProperty("analyzeResult").GetProperty("documents")[0].GetProperty("fields");
        var sourceItems = fields.GetProperty("Items").GetProperty("valueArray");
        using var handler = new AnalysisHandler(response);
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        RR.Common.Models.Receipt analyzedReceipt;
        var logger = new CapturingLogger<DocumentIntelligenceService>();
        await using (var context = new ApplicationDbContext(options))
        {
            await context.Database.EnsureCreatedAsync();
            await SeedTestUserAsync(context);
            var service = CreateService(context, handler, logger);
            var image = Image(contentType);
            var receipt = await service.AnalyzeImageAsync(image);
            analyzedReceipt = receipt;

            Assert.That(receipt.Id, Is.GreaterThan(0));
            Assert.That(receipt.Vendor.Name, Is.EqualTo(fields.GetProperty("MerchantName").GetProperty("valueString").GetString()));
            Assert.That(receipt.Vendor.Address!.StreetAddress, Is.EqualTo(fields.GetProperty("MerchantAddress").GetProperty("content").GetString()));
            var date = fields.GetProperty("TransactionDate").GetProperty("valueDate").GetString();
            var time = fields.GetProperty("TransactionTime").GetProperty("valueTime").GetString();
            Assert.That(receipt.TransactionDateTime, Is.EqualTo(DateTime.Parse($"{date}T{time}", CultureInfo.InvariantCulture)));
            Assert.That(sourceItems.GetArrayLength(), Is.EqualTo(5), "The captured fixture should contain five items.");
            Assert.That(receipt.Items, Has.Count.EqualTo(sourceItems.GetArrayLength()));
            for (var index = 0; index < sourceItems.GetArrayLength(); index++)
            {
                var source = sourceItems[index].GetProperty("valueObject");
                var item = receipt.Items[index];
                Assert.That(item.Name, Is.EqualTo(source.GetProperty("Description").GetProperty("valueString").GetString()));
                Assert.That(item.Id, Is.GreaterThan(0));
                if (index == 0)
                {
                    Assert.That(item.Quantity, Is.EqualTo(source.GetProperty("Quantity").GetProperty("valueNumber").GetSingle()));
                    Assert.That(item.PricePerQuantity, Is.EqualTo(source.GetProperty("Price").GetProperty("valueNumber").GetSingle()));
                }
                else
                {
                    Assert.That(item.Quantity, Is.EqualTo(1));
                    Assert.That(item.PricePerQuantity, Is.EqualTo(source.GetProperty("TotalPrice").GetProperty("valueNumber").GetSingle()));
                    Assert.That(receipt.AnalysisWarnings, Does.Contain($"Item {index + 1}: quantity was not recognized; assumed 1."));
                }
            }
            using var input = image.OpenReadStream();
            using var expected = new MemoryStream();
            await input.CopyToAsync(expected);
            Assert.That(handler.UploadedBytes, Is.EqualTo(expected.ToArray()));
        }

        var loggedJson = logger.Entries.Single(entry => entry.Level == LogLevel.Debug).Message;
        Assert.That(loggedJson, Does.Contain(response));

        await using var freshContext = new ApplicationDbContext(options);
        var saved = await freshContext.Receipts.Include(r => r.Vendor).ThenInclude(v => v.Address)
            .Include(r => r.Items).ThenInclude(i => i.Product).SingleAsync();
        Assert.That(saved.OriginalAnalysisResponse, Is.EqualTo(response));
        Assert.That(saved.Vendor.Name, Is.EqualTo(fields.GetProperty("MerchantName").GetProperty("valueString").GetString()));
        Assert.That(saved.Items.Select(i => i.Product.Name),
            Is.EquivalentTo(sourceItems.EnumerateArray().Select(i => i.GetProperty("valueObject").GetProperty("Description").GetProperty("valueString").GetString())));
        Assert.That(saved.Items.Select(i => i.OriginalRecognizedName), Is.EquivalentTo(saved.Items.Select(i => i.Product.Name)));
        Assert.That(saved.TransactionDateTime, Is.EqualTo(analyzedReceipt.TransactionDateTime));
        Assert.That(saved.Vendor.Address!.StreetAddress, Is.EqualTo(analyzedReceipt.Vendor.Address!.StreetAddress));
        foreach (var item in analyzedReceipt.Items)
        {
            var storedItem = saved.Items.Single(i => i.Id == item.Id);
            Assert.That(storedItem.Product.Name, Is.EqualTo(item.Name));
            Assert.That(storedItem.Quantity, Is.EqualTo(item.Quantity));
            Assert.That(storedItem.Measurement, Is.EqualTo(item.Measurement));
            Assert.That(storedItem.PricePerQuantity, Is.EqualTo(item.PricePerQuantity));
            Assert.That(storedItem.OriginalRecognizedName, Is.EqualTo(item.OriginalRecognizedName));
        }
        Assert.That(saved.ImageId, Is.Null);
        Assert.That(await freshContext.AzureImages.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task AnalyzeImage_SavesIncompleteReceiptWithExplicitWarnings()
    {
        const string document = """
            {"docType":"receipt","confidence":0.9,"fields":{
              "Items":{"type":"array","valueArray":[{"type":"object","valueObject":{}}]}}}
            """;
        using var handler = new AnalysisHandler(CreateResponse(document));
        await using var context = new ApplicationDbContext(DatabaseOptions());
        var receipt = await CreateService(context, handler).AnalyzeImageAsync(Image("image/png"));

        Assert.That(receipt.Id, Is.GreaterThan(0));
        Assert.That(receipt.Vendor.Name, Is.Empty);
        Assert.That(receipt.TransactionDateTime, Is.Null);
        Assert.That(receipt.Items.Single().Name, Is.Empty);
        Assert.That(receipt.Items.Single().Quantity, Is.EqualTo(1));
        Assert.That(receipt.Items.Single().PricePerQuantity, Is.Zero);
        Assert.That(receipt.AnalysisWarnings, Has.Count.EqualTo(5));
        Assert.That(await context.Receipts.CountAsync(), Is.EqualTo(1));
    }

    [TestCase(0)]
    [TestCase(2)]
    public async Task AnalyzeImage_RejectsMissingOrMultipleReceiptsWithoutSaving(int documentCount)
    {
        var response = JsonNode.Parse(await ReadRealResponseAsync())!;
        var documents = response["analyzeResult"]!["documents"]!.AsArray();
        var document = documents[0]!.DeepClone();
        documents.Clear();
        for (var index = 0; index < documentCount; index++)
            documents.Add(document.DeepClone());
        using var handler = new AnalysisHandler(response.ToJsonString());
        await using var context = new ApplicationDbContext(DatabaseOptions());
        var service = CreateService(context, handler);

        await Assert.ThrowsAsync<BadRequestException>(async () => await service.AnalyzeImageAsync(Image("image/png")));
        Assert.That(await context.Receipts.CountAsync(), Is.Zero);
        Assert.That(await context.Vendors.CountAsync(), Is.Zero);
        Assert.That(await context.Products.CountAsync(), Is.Zero);
    }

    [TestCase("empty")]
    [TestCase("pdf")]
    [TestCase("wrong-signature")]
    [TestCase("oversized")]
    public async Task AnalyzeImage_RejectsInvalidUploadsBeforeCallingAzure(string input)
    {
        var bytes = input switch
        {
            "empty" => Array.Empty<byte>(),
            "oversized" => new byte[ReceiptAnalysisService.MaximumImageBytes + 1],
            _ => Encoding.ASCII.GetBytes("%PDF-1.7"),
        };
        var image = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "image", "receipt")
        {
            Headers = new HeaderDictionary(),
            ContentType = input == "pdf" ? "application/pdf" : "image/png",
        };
        using var handler = new AnalysisHandler(await ReadRealResponseAsync());
        await using var context = new ApplicationDbContext(DatabaseOptions());

        await Assert.ThrowsAsync<BadRequestException>(async () =>
            await CreateService(context, handler).AnalyzeImageAsync(image));
        Assert.That(handler.RequestCount, Is.Zero);
        Assert.That(await context.Receipts.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task AnalyzeImage_PropagatesAzureFailureWithoutSaving()
    {
        using var handler = new AnalysisHandler("""{"error":{"code":"InvalidImage","message":"Unreadable image."}}""",
            HttpStatusCode.BadRequest);
        await using var context = new ApplicationDbContext(DatabaseOptions());

        await Assert.ThrowsAsync<RequestFailedException>(async () =>
            await CreateService(context, handler).AnalyzeImageAsync(Image("image/png")));
        Assert.That(await context.Receipts.CountAsync(), Is.Zero);
    }

    static DbContextOptions<ApplicationDbContext> DatabaseOptions() =>
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    static ReceiptAnalysisService CreateService(
        ApplicationDbContext context,
        AnalysisHandler handler,
        ILogger<DocumentIntelligenceService>? logger = null)
    {
        var client = CreateClient(handler);
        var securityService = new TestSecurityService();
        var productService = new ProductService(new ProductRepository(context), securityService);
        var receiptService = new ReceiptService(productService, new ReceiptRepository(context),
            securityService, null, null, null, null);
        return new ReceiptAnalysisService(
            new DocumentIntelligenceService(client, logger ?? NullLogger<DocumentIntelligenceService>.Instance),
            receiptService);
    }

    static DocumentAnalysisClient CreateClient(AnalysisHandler handler)
    {
        var options = new DocumentAnalysisClientOptions
        {
            Transport = new HttpClientTransport(new HttpClient(handler, disposeHandler: false)),
        };
        options.Retry.MaxRetries = 0;
        return new DocumentAnalysisClient(new Uri("https://azure.test"), new AzureKeyCredential("test-key"), options);
    }

    static string RealFixturePath() => Path.GetFullPath(Path.Combine(
        TestContext.CurrentContext.TestDirectory, "..", "..", "..", "Fixtures", "azure-receipt-response.json"));

    internal static async Task<ReceiptAnalysis> ReadRealAnalysisAsync()
    {
        var response = await ReadRealResponseAsync();
        using var handler = new AnalysisHandler(response);
        var service = new DocumentIntelligenceService(
            CreateClient(handler), NullLogger<DocumentIntelligenceService>.Instance);
        await using var image = new MemoryStream([0xff, 0xd8, 0xff]);
        return await service.AnalyzeReceiptAsync(image);
    }

    static async Task<string> ReadRealResponseAsync()
    {
        var path = RealFixturePath();
        if (!File.Exists(path))
            throw new FileNotFoundException(
                "The saved Azure response is required. Run the explicit capture test; see MVP-MAPPING.md.", path);
        return await File.ReadAllTextAsync(path);
    }

    static async Task<string> CaptureResponseAsync(DocumentAnalysisClient client, Stream image, string path)
    {
        var operation = await client.AnalyzeDocumentAsync(WaitUntil.Completed, "prebuilt-receipt", image);
        var response = operation.GetRawResponse().Content.ToString();
        using var json = JsonDocument.Parse(response);
        if (!json.RootElement.TryGetProperty("analyzeResult", out _))
            throw new InvalidDataException("The Azure response does not contain an analysis result.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, response);
        return new DocumentIntelligenceService(client, NullLogger<DocumentIntelligenceService>.Instance)
            .ExtractReceiptDataFromTextAsync(operation.Value);
    }

    sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
            where TState : notnull =>
            Entries.Add((logLevel, formatter(state, exception)));
    }

    static FormFile Image(string contentType)
    {
        byte[] bytes = contentType == "image/png"
            ? [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0x01]
            : [0xff, 0xd8, 0xff, 0x01];
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "image", "receipt")
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType,
        };
    }

    static string CreateResponse(string documents) => $$$"""
        {"status":"succeeded","createdDateTime":"2026-12-12T10:30:00Z","lastUpdatedDateTime":"2026-12-12T10:30:01Z",
         "analyzeResult":{"apiVersion":"2023-07-31","modelId":"prebuilt-receipt","stringIndexType":"utf16CodeUnit",
          "content":"Test shop","pages":[],"documents":[{{{documents}}}]}}
        """;

    internal static async Task SeedTestUserAsync(ApplicationDbContext context)
    {
        context.Users.Add(new UserDBO { Id = "test-user", ShortId = 1, UserName = "test-user" });
        await context.SaveChangesAsync();
    }

    internal sealed class TestSecurityService(int userId = 1) : ISecurityService
    {
        public Task<UserGroupDBO?> EnsureCanEdit(IOwnable ownable) => throw new InvalidOperationException("Unexpected authentication.");
        public Task<UserGroupDBO?> EnsureCanEditOwn(IOwnable ownable) => throw new InvalidOperationException("Unexpected authentication.");
        public Task<UserGroupDBO?> EnsureCanRead(IOwnable ownable) => throw new InvalidOperationException("Unexpected authentication.");
        public Task<UserGroupDBO?> EnsureCanReadOwn(IOwnable ownable) => throw new InvalidOperationException("Unexpected authentication.");
        public Task<UserDBO> GetUserAsync() => Task.FromResult(new UserDBO { ShortId = userId });
        public Task<UserGroupDBO?> GetUserGroup(int? groupId) => throw new InvalidOperationException("Unexpected authentication.");
        public Task<string> LoginAsync(Login user) => throw new InvalidOperationException("Unexpected authentication.");
        public Task<string> RefreshTokenAsync() => throw new InvalidOperationException("Unexpected authentication.");
        public Task<string> RegisterAsync(Login login) => throw new InvalidOperationException("Unexpected authentication.");
    }

    sealed class AnalysisHandler(string response, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        public byte[]? UploadedBytes { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            if (request.Method == HttpMethod.Post)
            {
                UploadedBytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
                if (status != HttpStatusCode.OK)
                    return new HttpResponseMessage(status) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
                var started = new HttpResponseMessage(HttpStatusCode.Accepted);
                started.Headers.Add("Operation-Location",
                    "https://azure.test/formrecognizer/documentModels/prebuilt-receipt/analyzeResults/test-operation?api-version=2023-07-31");
                return started;
            }
            return new HttpResponseMessage(status) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }
    }
}
