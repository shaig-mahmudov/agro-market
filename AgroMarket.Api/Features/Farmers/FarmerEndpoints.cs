namespace AgroMarket.Api.Features.Farmers;

public static class FarmerEndpoints
{
    public static IEndpointRouteBuilder MapFarmerEndpoints(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/farmers")
            .WithTags("Farmers");

        group.MapGet("/", ListFarmers.HandleList)
            .WithName("ListFarmers")
            .WithSummary("Browse and filter verified farmers by rating, approx. delivery time, region, and categories");

        group.MapGet("/highlighted", ListFarmers.HandleListHighlighted)
            .WithName("ListHighlightedFarmers")
            .WithSummary("List highlighted and top-rated farmers with their featured products");

        return api;
    }
}
