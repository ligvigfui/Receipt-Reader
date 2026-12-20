namespace RR.Service.Services;

public class ProductService(
    IProductRepository productRepository,
    ISecurityService securityService
) : IProductService
{
    public async Task<List<Product>> GetProductsAsync(SortPageFilter<Product> sortPageFilter) =>
        [.. (await productRepository.GetProductsAsync(sortPageFilter, (await securityService.GetUserAsync()).ShortId)).Select(x => (Product)x)];

    public Task<ProductDBO> GetOrCreateProductWithAliasAsync(ReceiptItem item, string? language, UserDBO user, UserGroupDBO? group) =>
        productRepository.GetOrCreateProductWithAliasAsync(item, language, user, group);

    public Task<List<ProductDBO>> GetSuggestionsAsync(string query, int maxResults = 5) =>
        productRepository.GetSuggestionsAsync(query, maxResults);
}