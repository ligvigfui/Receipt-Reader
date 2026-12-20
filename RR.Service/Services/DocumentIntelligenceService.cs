using Azure;
using Azure.AI.FormRecognizer.DocumentAnalysis;
using Microsoft.Extensions.Logging;
using RR.Common.Models.Enums;

namespace RR.Service.Services;

public class DocumentIntelligenceService(
    DocumentAnalysisClient client,
    ILogger<DocumentIntelligenceService> logger
    ) : IDocumentIntelligenceService
{
    public async Task<string> ExtractReceiptDataFromImageAsync(byte[] imageBytes)
    {
        using var stream = new MemoryStream(imageBytes);
        AnalyzeDocumentOperation operation = await client.AnalyzeDocumentAsync(WaitUntil.Completed, "prebuilt-receipt", stream);
        LogAnalysisResponse(operation);
        var receipts = operation.Value;
        return ExtractReceiptDataFromTextAsync( receipts );
    }

    public async Task<ReceiptAnalysis> AnalyzeReceiptAsync(Stream image, CancellationToken cancellationToken = default)
    {
        var operation = await client.AnalyzeDocumentAsync(
            WaitUntil.Completed, "prebuilt-receipt", image, cancellationToken: cancellationToken);
        var originalResponse = LogAnalysisResponse(operation);
        var result = operation.Value;
        if (result.Documents.Count != 1)
            throw new BadRequestException("The image must contain exactly one recognized receipt.");

        var fields = result.Documents[0].Fields;
        var receipt = new Receipt
        {
            Language = result.Languages.FirstOrDefault()?.Locale,
            Vendor = VendorFromContent(result.Content.Split('\n'), fields)
        };
        if (receipt.Vendor.Name.Length == 0)
            receipt.AnalysisWarnings.Add("Merchant name was not recognized.");
        if (fields.TryGetValue("MerchantAddress", out var address))
            receipt.Vendor.Address = new Address { StreetAddress = address.Content ?? "", City = "" };

        if (fields.TryGetValue("TransactionDate", out var date) && date.FieldType == DocumentFieldType.Date)
        {
            receipt.TransactionDateTime = date.Value.AsDate().Date;
            if (fields.TryGetValue("TransactionTime", out var time) && time.FieldType == DocumentFieldType.Time)
                receipt.TransactionDateTime += time.Value.AsTime();
        }
        else
            receipt.AnalysisWarnings.Add("Transaction date was not recognized.");

        if (fields.TryGetValue("Items", out var items) && items.FieldType == DocumentFieldType.List)
        {
            foreach (var itemField in items.Value.AsList())
            {
                if (itemField.FieldType != DocumentFieldType.Dictionary)
                    throw new BadRequestException("Azure returned an invalid receipt item.");
                var item = itemField.Value.AsDictionary();
                var index = receipt.Items.Count + 1;
                var name = ReadString(item, "Description") ?? "";
                if (name.Length == 0)
                    receipt.AnalysisWarnings.Add($"Item {index}: name was not recognized.");
                var quantity = ReadNumber(item, "Quantity");
                if (quantity is null)
                {
                    quantity = 1;
                    receipt.AnalysisWarnings.Add($"Item {index}: quantity was not recognized; assumed 1.");
                }
                var price = ReadNumber(item, "Price");
                var itemTotal = ReadNumber(item, "TotalPrice");
                if (price is null && itemTotal is not null && quantity > 0)
                    price = itemTotal / quantity;
                if (price is null)
                    receipt.AnalysisWarnings.Add($"Item {index}: unit price was not recognized; set to 0 for correction.");
                var unit = ReadString(item, "QuantityUnit");
                Measurement? measurement = unit?.ToLowerInvariant() switch
                {
                    "g" or "gram" or "grams" => Measurement.grams,
                    "kg" or "kilogram" or "kilograms" => Measurement.kilograms,
                    "l" or "liter" or "liters" => Measurement.liters,
                    "ml" or "milliliter" or "milliliters" => Measurement.milliliters,
                    "piece" or "pieces" or "pc" or "pcs" or "ea" or "db" or "darab" => Measurement.pieces,
                    _ => null,
                };
                if (unit is not null && measurement is null)
                    receipt.AnalysisWarnings.Add($"Item {index}: unrecognized unit '{unit}'; assumed pieces.");
                receipt.Items.Add(new ReceiptItem
                {
                    Name = name,
                    Quantity = (float)quantity.Value,
                    Measurement = measurement ?? Measurement.pieces,
                    PricePerQuantity = (float)(price ?? 0),
                });
            }
        }
        var total = ReadNumber(fields, FieldType.Total) ?? 0;
        if (receipt.Total != total)
            receipt.AnalysisWarnings.Add($"Total mismatch: receipt total {receipt.Total} does not match recognized total {total}.");
        else
            receipt.AnalysisWarnings = [.. receipt.AnalysisWarnings.Where(w => !w.EndsWith(": quantity was not recognized; assumed 1."))];

        if (receipt.Items.Count == 0)
            receipt.AnalysisWarnings.Add("No receipt items were recognized.");

        return new ReceiptAnalysis(receipt, originalResponse);
    }

    Vendor VendorFromContent(string[]? contentLines, IReadOnlyDictionary<string, DocumentField> fields)
    {
        if (contentLines.Length > 4 && contentLines[4].StartsWith("ADÓSZÁM: ") && int.TryParse(contentLines[1][..3], out _) && int.TryParse(contentLines[3][..3], out _))
        {
            var hq = new VendorHQ
            {
                Name = contentLines[0],
                Address = AddressFromString(contentLines[1]),
                TaxNumber = contentLines[4].Substring(8)
            };
            return new Vendor
            {
                VendorHQ = hq,
                Name = contentLines[2],
                Address = AddressFromString(contentLines[3]),
            };
        }
        if (contentLines.Length > 6 && contentLines[6].StartsWith("ADÓSZÁM: ") && int.TryParse(contentLines[1][..3], out _) && int.TryParse(contentLines[4][..3], out _))
        {
            var hq = new VendorHQ
            {
                Name = contentLines[0],
                Address = AddressFromString(contentLines[1], contentLines[2]),
                TaxNumber = contentLines[6].Substring(8)
            };
            return new Vendor
            {
                VendorHQ = hq,
                Name = contentLines[3],
                Address = AddressFromString(contentLines[4], contentLines[5]),
            };
        }
        if (contentLines.Length > 7 && contentLines[7].StartsWith("ADÓSZÁM: ") && int.TryParse(contentLines[1][..3], out _) && int.TryParse(contentLines[5][..3], out _))
        {
            var hq = new VendorHQ
            {
                Name = contentLines[0],
                Address = AddressFromString(contentLines[1], contentLines[2]),
                TaxNumber = contentLines[7].Substring(8)
            };
            return new Vendor
            {
                VendorHQ = hq,
                Name = $"{contentLines[3]} {contentLines[4]}",
                Address = AddressFromString(contentLines[5], contentLines[6]),
            };
        }
        return new Vendor
        {
            Name = ReadString(fields, "MerchantName") ?? "",
            Address = new Address
            {
                StreetAddress = ReadString(fields, "MerchantAddress") ?? "",
                City = "",
            }
        };
    }

    Address AddressFromString(string addressLine1, string addressLine2) =>
        AddressFromString(string.Join(' ', addressLine1, addressLine2));
    Address AddressFromString(string addressLine)
    {
        var addressSplit = addressLine.Split(' ');
        if (addressSplit[0].Length == 4 && int.TryParse(addressSplit[0], out _))
            return new Address
            {
                PostalCode = addressSplit[0],
                City = addressSplit[1],
                StreetAddress = string.Join(' ', addressSplit[2..]),
            };
        else
            return new Address
            {
                StreetAddress = addressLine,
                City = "",
            };
    }

    string LogAnalysisResponse(AnalyzeDocumentOperation operation)
    {
        var responseJson = operation.GetRawResponse().Content.ToString();
        logger.LogDebug("Azure receipt analysis result JSON: {AnalysisResultJson}", responseJson);
        return responseJson;
    }

    static string? ReadString(IReadOnlyDictionary<string, DocumentField> fields, string name) =>
        fields.TryGetValue(name, out var field) && field.FieldType == DocumentFieldType.String
            ? field.Value.AsString() : null;

    static double? ReadNumber(IReadOnlyDictionary<string, DocumentField> fields, ItemFieldType name) =>
        ReadNumber(fields, name.ToString());
    static double? ReadNumber(IReadOnlyDictionary<string, DocumentField> fields, FieldType name) =>
        ReadNumber(fields, name.ToString());
    static double? ReadNumber(IReadOnlyDictionary<string, DocumentField> fields, string name) =>
        !fields.TryGetValue(name, out var field) ? null : field.FieldType switch
        {
            DocumentFieldType.Double => field.Value.AsDouble(),
            DocumentFieldType.Int64 => field.Value.AsInt64(),
            DocumentFieldType.Currency => field.Value.AsCurrency().Amount,
            _ => null,
        };

    public string ExtractReceiptDataFromTextAsync(AnalyzeResult analyzeResult)
    {
        // https://aka.ms/formrecognizer/receiptfields
        var sb = new StringBuilder();
        foreach (AnalyzedDocument receipt in analyzeResult.Documents)
        {
            if (receipt.Fields.TryGetValue("MerchantName", out DocumentField merchantNameField))
            {
                if (merchantNameField.FieldType == DocumentFieldType.String)
                {
                    string merchantName = merchantNameField.Value.AsString();
                    sb.AppendLine($"Merchant Name: '{merchantName}', with confidence {merchantNameField.Confidence}");
                }
            }

            if (receipt.Fields.TryGetValue("TransactionDate", out DocumentField transactionDateField))
            {
                if (transactionDateField.FieldType == DocumentFieldType.Date)
                {
                    var transactionDate = transactionDateField.Value.AsDate();
                    sb.AppendLine($"Transaction Date: '{transactionDate}', with confidence {transactionDateField.Confidence}");
                }
            }

            if (receipt.Fields.TryGetValue("Items", out DocumentField itemsField))
            {
                if (itemsField.FieldType == DocumentFieldType.List)
                {
                    foreach (DocumentField itemField in itemsField.Value.AsList())
                    {
                        sb.AppendLine("Item:");
                        if (itemField.FieldType == DocumentFieldType.Dictionary)
                        {
                            var itemFields = itemField.Value.AsDictionary();
                            if (itemFields.TryGetValue("Description", out DocumentField itemDescriptionField))
                            {
                                if (itemDescriptionField.FieldType == DocumentFieldType.String)
                                {
                                    string itemDescription = itemDescriptionField.Value.AsString();
                                    sb.AppendLine($"  Description: '{itemDescription}', with confidence {itemDescriptionField.Confidence}");
                                }
                            }
                            if (itemFields.TryGetValue("TotalPrice", out DocumentField itemTotalPriceField))
                            {
                                if (itemTotalPriceField.FieldType == DocumentFieldType.Currency)
                                {
                                    var currency = itemTotalPriceField.Value.AsCurrency();
                                    double? itemTotalPrice = currency.Amount;
                                    sb.AppendLine($"  Total Price: '{itemTotalPrice}', with confidence {itemTotalPriceField.Confidence}");
                                }
                            }
                        }
                    }
                }
            }

            if (receipt.Fields.TryGetValue("Total", out DocumentField totalField))
            {
                if (totalField.FieldType == DocumentFieldType.Currency)
                {
                    var currency = totalField.Value.AsCurrency();
                    double? total = currency.Amount;
                    sb.AppendLine($"Total: '{total}', with confidence '{totalField.Confidence}'");
                }
            }
        }
        return sb.ToString();
    }
}
public enum ItemFieldType
{
    Description,
    Price,
    Quantity,
    QuantityUnit,
    TotalPrice,
}
public enum FieldType
{
    ReceiptType,
    MerchantName,
    MerchantPhoneNumber,
    MerchantAddress,
    TransactionDate,
    TransactionTime,
    Total,
    Subtotal,
    Tax,
    Tip,
    Items,
    Name,
    Quantity,
    Price,
    TotalPrice,
}

public static class DocumentFiledExtensions
{
    public static DocumentFieldValue? GetField(this IReadOnlyDictionary<string, DocumentField> fields, FieldType fieldType) =>
        fields.TryGetValue(fieldType.ToString(), out var field) ? field?.Value : null;
    public static DocumentFieldValue? GetField(this IReadOnlyDictionary<string, DocumentField> fields, ItemFieldType fieldType) =>
        fields.TryGetValue(fieldType.ToString(), out var field) ? field?.Value : null;
}