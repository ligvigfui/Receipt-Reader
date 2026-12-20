namespace RR.Service.Interfaces;

public interface IProductService
{
    Task<List<Product>> GetProductsAsync(SortPageFilter<Product> sortPageFilter);
    Task<ProductDBO> GetOrCreateProductWithAliasAsync(ReceiptItem item, string? language, UserDBO user, UserGroupDBO? group);
    Task<List<ProductDBO>> GetSuggestionsAsync(string query, int maxResults = 5);
}
