using System.Reflection;
using System.Text.RegularExpressions;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Features.Products;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Tests;

public sealed class ProductSearchHelperTests
{
    private sealed record SampleItem(
        Guid Id,
        string Category,
        string Title,
        string Description,
        string BusinessName,
        string Region,
        string Address);

    private static readonly IReadOnlyList<SampleItem> SeedCatalog =
    [
        new(
            DatabaseSeeder.ProductZiraPinkTomatoId,
            "Tomatoes",
            "Zira Pink Beefsteak Tomatoes",
            "Direct greenhouse-gate wholesale price (first-hand farmer rate, no middleman markup). Vine-ripened Absheron pink beefsteak tomatoes harvested at dawn.",
            "Zira Eco Greenhouses",
            "Absheron",
            "Zira Agro Park Block C, Khazar, Baku"),
        new(
            DatabaseSeeder.ProductCherryTomatoId,
            "Tomatoes",
            "Sweet Cluster Cherry Tomatoes",
            "First-hand greenhouse producer rate. Cluster cherry tomatoes on the vine with vibrant red skin and balanced acidity for HoReCa kitchens.",
            "Zira Eco Greenhouses",
            "Absheron",
            "Zira Agro Park Block C, Khazar, Baku"),
        new(
            DatabaseSeeder.ProductCulinaryHerbsId,
            "Greens",
            "Absheron Fresh Culinary Herbs Bundle",
            "Field-gate wholesale bundle rate (~0.13 AZN/bundle equivalent). Morning-cut coriander, dill, purple reyhan, and tarragon hydro-cooled at the farm.",
            "Zira Eco Greenhouses",
            "Absheron",
            "Zira Agro Park Block C, Khazar, Baku"),
        new(
            DatabaseSeeder.ProductBabyCucumberId,
            "Cucumbers",
            "Zira Crispy Baby Cucumbers",
            "Direct farm-gate price before Meyveli wholesale markup. Crunchy, thin-skinned Melita greenhouse cucumbers picked same morning.",
            "Zira Eco Greenhouses",
            "Absheron",
            "Zira Agro Park Block C, Khazar, Baku"),
        new(
            DatabaseSeeder.ProductGubaGoldenAppleId,
            "Fruits",
            "Guba Golden Delicious Apples",
            "Orchard-gate first-hand price in Guba (sold to middlemen at 0.48–0.65 AZN/kg). High-altitude Golden apples with crisp texture and honey aroma.",
            "Guba Highland Orchards",
            "Guba-Khachmaz",
            "Nugadi Village Rd 14, Guba"),
        new(
            DatabaseSeeder.ProductGubaHoneycrispId,
            "Fruits",
            "Guba Honeycrisp Orchard Apples",
            "Direct Guba cold-storage orchard price. Premium bi-color red and gold apples suited for desserts, fresh juice pressing, and table service.",
            "Guba Highland Orchards",
            "Guba-Khachmaz",
            "Nugadi Village Rd 14, Guba"),
        new(
            DatabaseSeeder.ProductKhachmazPotatoId,
            "Potatoes",
            "Khachmaz Agria Roasting Potatoes",
            "First-hand field-gate sack price (0.29–0.41 AZN/kg at farm gate). High-starch yellow-flesh potatoes graded for fries, roasting, and mash.",
            "Guba Highland Orchards",
            "Guba-Khachmaz",
            "Nugadi Village Rd 14, Guba"),
        new(
            DatabaseSeeder.ProductLankaranMandarinId,
            "Fruits",
            "Lankaran Satsuma Mandarins",
            "Direct Lankaran grove-gate price (sold to middleman trucks at 0.58–0.80 AZN/kg). Seedless, easy-peel subtropical mandarins.",
            "Lankaran Citrus & Subtropics",
            "Lankaran-Astara",
            "Hirkan Highway 8, Lankaran"),
        new(
            DatabaseSeeder.ProductAstaraLemonId,
            "Fruits",
            "Astara Aromatic Meyer Lemons",
            "First-hand Astara citrus grove rate (0.88–1.16 AZN/kg). Thin-rinded, deep yellow Meyer lemons prized for seafood, tea service, and bar craft.",
            "Lankaran Citrus & Subtropics",
            "Lankaran-Astara",
            "Hirkan Highway 8, Lankaran"),
        new(
            DatabaseSeeder.ProductGoychayPomegranateId,
            "Fruits",
            "Goychay Guloysha Pomegranates",
            "Direct orchard-gate wholesale price (0.68–0.90 AZN/kg). Ruby-red, thin-skinned Guloysha pomegranates for fresh pressing, narsharab, and grill.",
            "Lankaran Citrus & Subtropics",
            "Lankaran-Astara",
            "Hirkan Highway 8, Lankaran"),
        new(
            DatabaseSeeder.ProductBardaOnionId,
            "Onions",
            "Barda Golden & Red Cooking Onions",
            "Field-gate sack price (0.24–0.32 AZN/kg paid to farmers by wholesale buyers). Sun-cured, firm cooking onions for stocks, kebabs, and grill.",
            "Guba Highland Orchards",
            "Guba-Khachmaz",
            "Nugadi Village Rd 14, Guba"),
        new(
            DatabaseSeeder.ProductZiraEggplantId,
            "Tomatoes",
            "Zira Glossy Purple Eggplants (Badımcan)",
            "First-hand farm-gate price (0.39–0.54 AZN/kg). Seedless, thin-skinned purple eggplants ideal for mangal salad, dolma, and charcoal grilling.",
            "Zira Eco Greenhouses",
            "Absheron",
            "Zira Agro Park Block C, Khazar, Baku")
    ];

    [Theory]
    [InlineData("İspanaq", "ispanaq")]
    [InlineData("Göyərti", "goyerti")]
    [InlineData("Çəhrayı  Pomidor", "cehrayi pomidor")]
    [InlineData("SOĞANLAR", "soganlar")]
    [InlineData("Şüyüd", "suyud")]
    public void Normalize_HandlesAzerbaijaniDiacriticsAndTurkishI(string input, string expected)
    {
        Assert.Equal(expected, ProductSearchHelper.Normalize(input));
    }

    [Theory]
    [InlineData("pomidor", "Tomatoes")]
    [InlineData("Pomidorlar", "Tomatoes")]
    [InlineData("xiyar", "Cucumbers")]
    [InlineData("kartof", "Potatoes")]
    [InlineData("göyərti", "Greens")]
    [InlineData("goyerti", "Greens")]
    [InlineData("meyvə", "Fruits")]
    [InlineData("Meyvələr", "Fruits")]
    [InlineData("soğan", "Onions")]
    [InlineData("sogan", "Onions")]
    public void ResolveCategoryFilter_MapsAzerbaijaniToCanonicalCategories(string input, string expected)
    {
        Assert.Equal(expected, ProductSearchHelper.ResolveCategoryFilter(input));
    }

    [Theory]
    [InlineData("pomidor", "tomato")]
    [InlineData("Pomidorlar", "tomatoes")]
    [InlineData("xiyar", "cucumber")]
    [InlineData("kartof", "potato")]
    [InlineData("göyərti", "greens")]
    [InlineData("goyerti", "greens")]
    [InlineData("meyvə", "fruit")]
    [InlineData("meyvələr", "fruits")]
    [InlineData("soğan", "onion")]
    [InlineData("sogan", "onion")]
    [InlineData("alma", "apple")]
    [InlineData("almalar", "apples")]
    [InlineData("naringi", "mandarin")]
    [InlineData("limon", "lemon")]
    [InlineData("nar", "pomegranate")]
    [InlineData("narı", "pomegranate")]
    [InlineData("badımcan", "eggplant")]
    [InlineData("badimcan", "eggplant")]
    [InlineData("keşniş", "coriander")]
    [InlineData("şüyüd", "dill")]
    [InlineData("tərxun", "tarragon")]
    [InlineData("çəhrayı pomidor", "pink tomato")]
    [InlineData("cehrayi pomidor", "pink tomato")]
    [InlineData("quba alma", "guba apple")]
    [InlineData("lənkəran naringi", "lankaran mandarin")]
    [InlineData("gülöyşə", "guloysha")]
    [InlineData("pomid", "tomato")]
    public void AzerbaijaniSearch_MatchesSameProductsAsEnglish(string azerbaijaniQuery, string englishQuery)
    {
        var azIds = SimulateSearch(azerbaijaniQuery).Select(p => p.Id).OrderBy(x => x).ToList();
        var enIds = SimulateSearch(englishQuery).Select(p => p.Id).OrderBy(x => x).ToList();

        Assert.NotEmpty(azIds);
        Assert.Equal(enIds, azIds);
    }

    [Fact]
    public void AzerbaijaniPomegranateSearch_DoesNotFalseMatchCulinaryHerbs()
    {
        var results = SimulateSearch("nar");
        Assert.Single(results);
        Assert.Equal(DatabaseSeeder.ProductGoychayPomegranateId, results[0].Id);
    }

    [Fact]
    public void AzerbaijaniInflectedAndPrefixTerms_MatchAzerbaijaniProductTitles()
    {
        var strawberryProduct = new SampleItem(
            Guid.NewGuid(),
            "Fruits",
            "Zirə Şirin Çiyələyi",
            "Təzə istixana çiyələyi",
            "Zirə Bağları",
            "Abşeron",
            "Zirə qəsəbəsi");

        Assert.True(MatchesSearch(strawberryProduct, "çiyələk"));
        Assert.True(MatchesSearch(strawberryProduct, "ciyelek"));
        Assert.True(MatchesSearch(strawberryProduct, "strawberry"));
        Assert.True(MatchesSearch(strawberryProduct, "ciye"));
    }

    [Theory]
    [InlineData("Quba", "Guba")]
    [InlineData("Lənkəran", "Lankaran")]
    [InlineData("Abşeron", "Absheron")]
    [InlineData("Zirə", "Zira")]
    public void RegionFilter_MatchesSameProductsInAzerbaijaniAndEnglish(string azRegion, string enRegion)
    {
        var azIds = SimulateRegion(azRegion).Select(p => p.Id).OrderBy(x => x).ToList();
        var enIds = SimulateRegion(enRegion).Select(p => p.Id).OrderBy(x => x).ToList();

        Assert.NotEmpty(azIds);
        Assert.Equal(enIds, azIds);
    }

    [Fact]
    public void SearchAndRegionPredicates_TranslateCleanlyToPostgresSql()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=agromarket_design;Username=postgres;Password=postgres")
            .Options;

        using var db = new AppDbContext(options);

        var searchPredicate = ProductSearchHelper.BuildSearchPredicate("çəhrayı pomidor");
        var regionPredicate = ProductSearchHelper.BuildRegionPredicate("Quba");

        Assert.NotNull(searchPredicate);
        Assert.NotNull(regionPredicate);

        var sql = db.Products
            .AsNoTracking()
            .Where(searchPredicate!)
            .Where(regionPredicate!)
            .ToQueryString();

        Assert.Contains("ILIKE", sql, StringComparison.OrdinalIgnoreCase);

        var farmerSearch = ProductSearchHelper.BuildFarmerSearchPredicate("ccmber");
        var farmerRegion = ProductSearchHelper.BuildFarmerRegionPredicate("lenkrn");
        Assert.NotNull(farmerSearch);
        Assert.NotNull(farmerRegion);

        var farmerSql = db.Users
            .AsNoTracking()
            .Where(farmerSearch!)
            .Where(farmerRegion!)
            .ToQueryString();

        Assert.Contains("ILIKE", farmerSql, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("fruit")]
    [InlineData("fruits")]
    [InlineData("meyvə")]
    [InlineData("meyveler")]
    public void FruitSearch_DoesNotMatchCucumbers_EvenWhenDescriptionMentionsMeyveli(string query)
    {
        var results = SimulateSearch(query);
        Assert.NotEmpty(results);
        Assert.DoesNotContain(results, r => r.Id == DatabaseSeeder.ProductBabyCucumberId);
        Assert.All(results, r => Assert.Equal("Fruits", r.Category));
    }

    [Theory]
    [InlineData("ptato", "potato")]
    [InlineData("ccmber", "cucumber")]
    [InlineData("cucmber", "cucumber")]
    [InlineData("tomto", "tomato")]
    [InlineData("pamidor", "tomato")]
    [InlineData("pomdr", "tomato")]
    [InlineData("xyar", "cucumber")]
    [InlineData("xiyr", "cucumber")]
    [InlineData("krtfo", "potato")]
    [InlineData("kartf", "potato")]
    [InlineData("sogn", "onion")]
    [InlineData("goyrt", "greens")]
    [InlineData("badmcan", "eggplant")]
    [InlineData("egplnt", "eggplant")]
    [InlineData("narngi", "mandarin")]
    [InlineData("lmon", "lemon")]
    [InlineData("almaa", "apple")]
    [InlineData("pomegrante", "pomegranate")]
    public void TypoTolerantSearch_MatchesMostProbableProduce_InEnglishAndAzerbaijani(string typoQuery, string canonicalQuery)
    {
        var typoIds = SimulateSearch(typoQuery).Select(p => p.Id).OrderBy(x => x).ToList();
        var canonicalIds = SimulateSearch(canonicalQuery).Select(p => p.Id).OrderBy(x => x).ToList();

        Assert.NotEmpty(typoIds);
        Assert.Equal(canonicalIds, typoIds);
    }

    [Theory]
    [InlineData("lenkrn", "Lankaran")]
    [InlineData("qubaa", "Guba")]
    [InlineData("abshrn", "Absheron")]
    public void TypoTolerantRegion_MatchesExpectedRegion(string typoRegion, string canonicalRegion)
    {
        var typoIds = SimulateRegion(typoRegion).Select(p => p.Id).OrderBy(x => x).ToList();
        var canonicalIds = SimulateRegion(canonicalRegion).Select(p => p.Id).OrderBy(x => x).ToList();

        Assert.NotEmpty(typoIds);
        Assert.Equal(canonicalIds, typoIds);
    }

    [Fact]
    public void FuzzyRecordScore_MatchesCustomTypos_AndRejectsUnrelatedGibberish()
    {
        var hit = ProductSearchHelper.ComputeFuzzyRecordScore(
            "honeycrsp",
            "Guba Honeycrisp Orchard Apples",
            "Fruits",
            "Guba Highland Orchards");

        var miss = ProductSearchHelper.ComputeFuzzyRecordScore(
            "zzzzzz",
            "Guba Honeycrisp Orchard Apples",
            "Fruits",
            "Guba Highland Orchards");

        Assert.True(hit >= 0.70, $"Expected fuzzy score >= 0.70, got {hit}");
        Assert.Equal(0, miss);
    }

    private static List<SampleItem> SimulateSearch(string search)
    {
        var tokenGroups = ProductSearchHelper.ExpandSearchQueryPatterns(search);
        return SeedCatalog
            .Where(item => tokenGroups.All(patterns => patterns.Any(pat =>
                ILike(item.Title, pat) ||
                ILike(item.Category, pat) ||
                ILike(item.Description, pat) ||
                ILike(item.BusinessName, pat) ||
                ILike(item.Region, pat))))
            .ToList();
    }

    private static bool MatchesSearch(SampleItem item, string search)
    {
        var tokenGroups = ProductSearchHelper.ExpandSearchQueryPatterns(search);
        return tokenGroups.All(patterns => patterns.Any(pat =>
            ILike(item.Title, pat) ||
            ILike(item.Category, pat) ||
            ILike(item.Description, pat) ||
            ILike(item.BusinessName, pat) ||
            ILike(item.Region, pat)));
    }

    private static List<SampleItem> SimulateRegion(string region)
    {
        var tokenGroups = ProductSearchHelper.ExpandSearchQueryPatterns(region);
        return SeedCatalog
            .Where(item => tokenGroups.All(patterns => patterns.Any(pat =>
                ILike(item.Region, pat) ||
                ILike(item.Address, pat))))
            .ToList();
    }

    private static bool ILike(string? value, string pattern)
    {
        if (value is null) return false;
        var regexPattern = "^" + Regex.Escape(pattern).Replace("%", ".*").Replace("_", ".") + "$";
        return Regex.IsMatch(value, regexPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
    }
}
