namespace EcommerceApi.Configuration;

public class StoreSettings
{
    public const string SectionName = "Store";
    public string Name { get; set; } = "NexCart Commerce";
    public decimal TaxRatePercent { get; set; } = 18.0m; // Configurable GST / VAT %
    public decimal ShippingFee { get; set; } = 99.0m;
    public decimal FreeShippingThreshold { get; set; } = 999.0m;
    public int DefaultLowStockThreshold { get; set; } = 10;
}
