namespace Elzsi.Api.Constants;

public static class DefaultStock
{
    public static readonly (string Code, string Name, byte Decimals)[] Units =
    {
        ("kg", "Kilogram", 2), ("ton", "Tonne", 3), ("bag", "Bag", 0), ("nos", "Numbers", 0),
        ("m", "Metre", 2), ("sqm", "Square metre", 2), ("cum", "Cubic metre", 3), ("ltr", "Litre", 2)
    };

    public static readonly string[] Categories =
    {
        "Cement and Concrete", "Steel and Reinforcement", "Sand and Aggregates", "Bricks and Blocks",
        "Electrical", "Plumbing", "Paint and Finishes", "Safety and Tools", "Other"
    };

    public const string MainWarehouse = "Main Warehouse";
}