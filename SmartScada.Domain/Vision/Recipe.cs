namespace SmartScada.Domain.Vision;

public sealed class Recipe
{
    public string Id { get; }
    public string Name { get; }
    public string ProductCode { get; }
    public Dictionary<string, object> Parameters { get; }

    public Recipe(string id, string name, string productCode)
    {
        Id = id;
        Name = name;
        ProductCode = productCode;
        Parameters = new Dictionary<string, object>();
    }
}
