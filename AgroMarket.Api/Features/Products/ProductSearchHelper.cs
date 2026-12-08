using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using AgroMarket.Api.Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgroMarket.Api.Features.Products;

public static class ProductSearchHelper
{
    private sealed record SearchTerm(string Text, bool WordStartOnly = false, bool ExactWordOnly = false);

    private sealed record SynonymGroup(
        IReadOnlyList<string> LookupKeys,
        IReadOnlyList<SearchTerm> SearchTerms);

    private static readonly char[] TokenSeparators =
        [' ', '\t', '\r', '\n', ',', ';', '/', '\\', '(', ')', '[', ']', '&', '+', '-', '.'];

    private static readonly string[] AzerbaijaniSuffixes =
    [
        "larindan", "lerinden", "lardan", "lerden",
        "larinin", "lerinin", "larina", "lerine",
        "larinda", "lerinde", "lari", "leri",
        "lar", "ler",
        "sinin", "sunun", "sini", "sunu", "sina", "suna", "sinda", "sunda",
        "nin", "nun", "ndan", "nden",
        "si", "su", "ni", "nu", "na", "ne", "da", "de", "dan", "den",
        "in", "un", "ya", "ye", "i", "u", "a", "e"
    ];

    private static readonly IReadOnlyList<SynonymGroup> SynonymGroups =
    [
        // Core categories & seeded products
        Group(
            ["tomato", "tomatoes", "tomat", "pomidor", "pomidorlar"],
            [T("tomato"), T("tomatoes"), T("pomidor"), T("pomidorlar")]),
        Group(
            ["cherry", "cerri"],
            [T("cherry"), T("çerri"), T("cerri")]),
        Group(
            ["cucumber", "cucumbers", "xiyar", "xiyarlar"],
            [T("cucumber"), T("cucumbers"), T("xiyar"), T("xiyarlar")]),
        Group(
            ["potato", "potatoes", "kartof", "kartoflar"],
            [T("potato"), T("potatoes"), T("kartof"), T("kartoflar")]),
        Group(
            ["greens", "herb", "herbs", "goyerti", "goyertiler", "yasilliq", "yesillik"],
            [T("greens"), T("herb"), T("herbs"), T("göyərti"), T("goyerti"), T("göyərtilər"), T("goyertiler"), T("yaşıllıq"), T("yasilliq")]),
        Group(
            ["green", "yasil"],
            [T("green"), T("yaşıl"), T("yasil")]),
        Group(
            ["fruit", "fruits", "meyve", "meyveler"],
            [T("fruit"), T("fruits"), T("meyvə", exactWordOnly: true), T("meyve", exactWordOnly: true), T("meyvələr"), T("meyveler")]),
        Group(
            ["vegetable", "vegetables", "terevez", "terevezler"],
            [T("vegetable"), T("vegetables"), T("tərəvəz"), T("terevez"), T("tərəvəzlər"), T("terevezler")]),
        Group(
            ["onion", "onions", "sogan", "soganlar"],
            [T("onion"), T("onions"), T("soğan"), T("sogan"), T("soğanlar"), T("soganlar")]),
        Group(
            ["eggplant", "eggplants", "aubergine", "badimcan", "badimcanlar"],
            [T("eggplant"), T("eggplants"), T("aubergine"), T("badımcan"), T("badimcan"), T("badımcanlar"), T("badimcanlar")]),
        Group(
            ["apple", "apples", "alma", "almalar"],
            [T("apple"), T("apples"), T("alma"), T("almalar")]),
        Group(
            ["mandarin", "mandarins", "tangerine", "tangerines", "satsuma", "naringi", "naringiler", "mandarinler"],
            [T("mandarin"), T("mandarins"), T("tangerine"), T("tangerines"), T("satsuma"), T("naringi"), T("naringilər"), T("naringiler"), T("mandarinlər"), T("mandarinler")]),
        Group(
            ["lemon", "lemons", "limon", "limonlar"],
            [T("lemon"), T("lemons"), T("limon"), T("limonlar")]),
        Group(
            ["pomegranate", "pomegranates", "nar", "narlar"],
            [T("pomegranate"), T("pomegranates"), T("nar", wordStartOnly: true), T("narlar"), T("narı"), T("nari")]),
        Group(
            ["guloysha", "guloyse"],
            [T("guloysha"), T("gülöyşə"), T("guloyse")]),

        // Specific herbs & greens
        Group(
            ["coriander", "cilantro", "kesnis", "keshnish"],
            [T("coriander"), T("cilantro"), T("keşniş"), T("kesnis"), T("keshnish")]),
        Group(
            ["dill", "suyud", "shuyud"],
            [T("dill"), T("şüyüd"), T("suyud"), T("shuyud")]),
        Group(
            ["basil", "reyhan"],
            [T("basil"), T("reyhan")]),
        Group(
            ["tarragon", "terxun"],
            [T("tarragon"), T("tərxun"), T("terxun")]),
        Group(
            ["parsley", "ceferi", "petruska"],
            [T("parsley"), T("cəfəri"), T("ceferi"), T("petruşka"), T("petruska")]),
        Group(
            ["mint", "nane"],
            [T("mint"), T("nanə"), T("nane")]),
        Group(
            ["spinach", "ispanaq"],
            [T("spinach"), T("ispanaq")]),
        Group(
            ["lettuce", "kahi"],
            [T("lettuce"), T("kahı"), T("kahi")]),
        Group(
            ["arugula", "rocket", "rukkola"],
            [T("arugula"), T("rocket"), T("rukkola")]),

        // Other common produce
        Group(
            ["pepper", "peppers", "biber", "biberler"],
            [T("pepper"), T("peppers"), T("bibər"), T("biber"), T("bibərlər"), T("biberler")]),
        Group(
            ["bell pepper", "sweet pepper", "sirin biber"],
            [T("bell pepper"), T("sweet pepper"), T("şirin bibər"), T("sirin biber")]),
        Group(
            ["chili", "hot pepper", "aci biber"],
            [T("chili"), T("hot pepper"), T("acı bibər"), T("aci biber")]),
        Group(
            ["garlic", "sarimsaq"],
            [T("garlic"), T("sarımsaq"), T("sarimsaq")]),
        Group(
            ["carrot", "carrots", "kok", "yerkoku", "yer koku"],
            [T("carrot"), T("carrots"), T("kök", wordStartOnly: true), T("kok", wordStartOnly: true), T("yerkökü"), T("yerkoku"), T("yer kökü"), T("yer koku")]),
        Group(
            ["cabbage", "kelem", "ag kelem"],
            [T("cabbage"), T("kələm"), T("kelem")]),
        Group(
            ["cauliflower", "gul kelemi"],
            [T("cauliflower"), T("gül kələmi"), T("gul kelemi")]),
        Group(
            ["beet", "beets", "beetroot", "cugundur"],
            [T("beet"), T("beets"), T("beetroot"), T("çuğundur"), T("cugundur")]),
        Group(
            ["radish", "turp"],
            [T("radish"), T("turp")]),
        Group(
            ["zucchini", "courgette", "kabak", "yunan qabagi"],
            [T("zucchini"), T("courgette"), T("kabak"), T("yunan qabağı"), T("yunan qabagi")]),
        Group(
            ["pumpkin", "squash", "balqabaq", "qabaq"],
            [T("pumpkin"), T("squash"), T("balqabaq"), T("qabaq")]),
        Group(
            ["sweet potato", "sirin kartof"],
            [T("sweet potato"), T("şirin kartof"), T("sirin kartof")]),
        Group(
            ["green onion", "scallion", "yasil sogan"],
            [T("green onion"), T("scallion"), T("yaşıl soğan"), T("yasil sogan")]),
        Group(
            ["corn", "maize", "qargidali"],
            [T("corn"), T("maize"), T("qarğıdalı"), T("qargidali")]),
        Group(
            ["bean", "beans", "lobya"],
            [T("bean"), T("beans"), T("lobya")]),
        Group(
            ["pea", "peas", "chickpea", "noxud"],
            [T("pea", wordStartOnly: true), T("peas"), T("chickpea"), T("noxud")]),
        Group(
            ["mushroom", "mushrooms", "gobelek"],
            [T("mushroom"), T("mushrooms"), T("göbələk"), T("gobelek")]),
        Group(
            ["olive", "olives", "zeytun"],
            [T("olive"), T("olives"), T("zeytun")]),
        Group(
            ["strawberry", "strawberries", "ciyelek"],
            [T("strawberry"), T("strawberries"), T("çiyələk"), T("ciyelek"), T("çiyələ")]),
        Group(
            ["gilas", "albali", "visne"],
            [T("cherry"), T("cherries"), T("gilas"), T("albalı"), T("albali"), T("vişnə"), T("visne")]),
        Group(
            ["peach", "peaches", "saftali", "shaftali"],
            [T("peach"), T("peaches"), T("şaftalı"), T("saftali"), T("shaftali")]),
        Group(
            ["apricot", "apricots", "erik"],
            [T("apricot"), T("apricots"), T("ərik"), T("erik"), T("əriyi")]),
        Group(
            ["plum", "plums", "gavali", "alca"],
            [T("plum"), T("plums"), T("gavalı"), T("gavali"), T("alça"), T("alca")]),
        Group(
            ["grape", "grapes", "uzum"],
            [T("grape"), T("grapes"), T("üzüm"), T("uzum")]),
        Group(
            ["pear", "pears", "armud"],
            [T("pear"), T("pears"), T("armud")]),
        Group(
            ["watermelon", "watermelons", "qarpiz"],
            [T("watermelon"), T("watermelons"), T("qarpız"), T("qarpiz")]),
        Group(
            ["melon", "melons", "qovun", "yemis"],
            [T("melon"), T("melons"), T("qovun"), T("yemiş"), T("yemis")]),
        Group(
            ["quince", "heyva"],
            [T("quince"), T("heyva")]),
        Group(
            ["persimmon", "persimmons", "xurma", "karalyok"],
            [T("persimmon"), T("persimmons"), T("xurma"), T("karalyok")]),
        Group(
            ["fig", "figs", "encir"],
            [T("fig", wordStartOnly: true), T("figs"), T("əncir"), T("encir")]),
        Group(
            ["mulberry", "mulberries", "tut"],
            [T("mulberry"), T("mulberries"), T("tut", wordStartOnly: true)]),
        Group(
            ["orange", "oranges", "portagal", "apelsin"],
            [T("orange"), T("oranges"), T("portağal"), T("portagal"), T("apelsin")]),
        Group(
            ["citrus", "sitrus"],
            [T("citrus"), T("sitrus")]),
        Group(
            ["walnut", "walnuts", "qoz"],
            [T("walnut"), T("walnuts"), T("qoz", wordStartOnly: true)]),
        Group(
            ["hazelnut", "hazelnuts", "findiq"],
            [T("hazelnut"), T("hazelnuts"), T("fındıq"), T("findiq")]),
        Group(
            ["almond", "almonds", "badam"],
            [T("almond"), T("almonds"), T("badam")]),
        Group(
            ["chestnut", "chestnuts", "sabalid"],
            [T("chestnut"), T("chestnuts"), T("şabalıd"), T("sabalid")]),
        Group(
            ["honey", "bal"],
            [T("honey"), T("bal", wordStartOnly: true)]),

        // Attributes & descriptive words
        Group(
            ["pink", "cehrayi", "chehrayi"],
            [T("pink"), T("çəhrayı"), T("cehrayi")]),
        Group(
            ["red", "qirmizi"],
            [T("red"), T("qırmızı"), T("qirmizi")]),
        Group(
            ["golden", "gold", "qizil", "qizili"],
            [T("golden"), T("gold"), T("qızıl"), T("qizil"), T("qızılı"), T("qizili")]),
        Group(
            ["yellow", "sari"],
            [T("yellow"), T("sarı"), T("sari")]),
        Group(
            ["purple", "benovseyi"],
            [T("purple"), T("bənövşəyi"), T("benovseyi")]),
        Group(
            ["white", "ag"],
            [T("white"), T("ağ", wordStartOnly: true), T("ag", wordStartOnly: true)]),
        Group(
            ["sweet", "sirin"],
            [T("sweet"), T("şirin"), T("sirin")]),
        Group(
            ["fresh", "teze"],
            [T("fresh"), T("təzə"), T("teze")]),
        Group(
            ["crispy", "xirciltili"],
            [T("crispy"), T("xırçıltılı"), T("xirciltili")]),
        Group(
            ["baby", "korpe", "xirda"],
            [T("baby"), T("körpə"), T("korpe"), T("xırda"), T("xirda")]),
        Group(
            ["organic", "orqanik", "tebii", "eco", "eko"],
            [T("organic"), T("orqanik"), T("təbii"), T("tebii"), T("eco", wordStartOnly: true), T("eko", wordStartOnly: true)]),
        Group(
            ["greenhouse", "istixana", "parnik"],
            [T("greenhouse"), T("istixana"), T("parnik")]),
        Group(
            ["orchard", "bag", "baglar", "baglari"],
            [T("orchard"), T("bağ", wordStartOnly: true), T("bag", wordStartOnly: true), T("bağlar"), T("bağları")]),
        Group(
            ["farm", "ferma", "teserrufat"],
            [T("farm"), T("ferma"), T("təsərrüfat"), T("teserrufat")]),
        Group(
            ["roasting", "qizartmaliq"],
            [T("roasting"), T("qızartmalıq"), T("qizartmaliq")]),
        Group(
            ["cooking", "yemeklik"],
            [T("cooking"), T("yeməklik"), T("yemeklik")]),
        Group(
            ["bundle", "deste"],
            [T("bundle"), T("dəstə"), T("deste")]),
        Group(
            ["aromatic", "etirli"],
            [T("aromatic"), T("ətirli"), T("etirli")]),

        // Regions & cities
        Group(
            ["baku", "baki"],
            [T("baku"), T("bakı"), T("baki")]),
        Group(
            ["absheron", "abseron"],
            [T("absheron"), T("abşeron"), T("abseron")]),
        Group(
            ["zira", "zire"],
            [T("zira"), T("zirə"), T("zire")]),
        Group(
            ["guba", "quba"],
            [T("guba"), T("quba")]),
        Group(
            ["khachmaz", "xacmaz"],
            [T("khachmaz"), T("xaçmaz"), T("xacmaz")]),
        Group(
            ["lankaran", "lenkeran"],
            [T("lankaran"), T("lənkəran"), T("lenkeran")]),
        Group(
            ["astara"],
            [T("astara")]),
        Group(
            ["goychay", "goycay"],
            [T("goychay"), T("göyçay"), T("goycay")]),
        Group(
            ["barda", "berde"],
            [T("barda"), T("bərdə"), T("berde")]),
        Group(
            ["sheki", "seki"],
            [T("sheki"), T("şəki"), T("seki")]),
        Group(
            ["zagatala", "zaqatala"],
            [T("zagatala"), T("zaqatala")]),
        Group(
            ["ganja", "gence"],
            [T("ganja"), T("gəncə"), T("gence")]),
        Group(
            ["shamkir", "semkir"],
            [T("shamkir"), T("şəmkir"), T("semkir")]),
        Group(
            ["gabala", "qebele"],
            [T("gabala"), T("qəbələ"), T("qebele")]),
        Group(
            ["khazar", "xezer"],
            [T("khazar"), T("xəzər"), T("xezer")]),
    ];

    private static readonly Dictionary<string, List<SynonymGroup>> LookupIndex = BuildLookupIndex();

    private static readonly Dictionary<string, string> CategoryMap = new(StringComparer.Ordinal)
    {
        ["tomato"] = "Tomatoes",
        ["tomatoes"] = "Tomatoes",
        ["pomidor"] = "Tomatoes",
        ["pomidorlar"] = "Tomatoes",
        ["cucumber"] = "Cucumbers",
        ["cucumbers"] = "Cucumbers",
        ["xiyar"] = "Cucumbers",
        ["xiyarlar"] = "Cucumbers",
        ["potato"] = "Potatoes",
        ["potatoes"] = "Potatoes",
        ["kartof"] = "Potatoes",
        ["kartoflar"] = "Potatoes",
        ["green"] = "Greens",
        ["greens"] = "Greens",
        ["herb"] = "Greens",
        ["herbs"] = "Greens",
        ["goyerti"] = "Greens",
        ["goyertiler"] = "Greens",
        ["yasilliq"] = "Greens",
        ["fruit"] = "Fruits",
        ["fruits"] = "Fruits",
        ["meyve"] = "Fruits",
        ["meyveler"] = "Fruits",
        ["onion"] = "Onions",
        ["onions"] = "Onions",
        ["sogan"] = "Onions",
        ["soganlar"] = "Onions",
    };

    private static SearchTerm T(string text, bool wordStartOnly = false, bool exactWordOnly = false)
        => new(text, wordStartOnly, exactWordOnly);

    private static SynonymGroup Group(string[] lookupKeys, SearchTerm[] searchTerms) =>
        new(lookupKeys, searchTerms);

    private static Dictionary<string, List<SynonymGroup>> BuildLookupIndex()
    {
        var index = new Dictionary<string, List<SynonymGroup>>(StringComparer.Ordinal);
        foreach (var group in SynonymGroups)
        {
            foreach (var rawKey in group.LookupKeys)
            {
                var key = Normalize(rawKey);
                if (string.IsNullOrEmpty(key)) continue;

                if (!index.TryGetValue(key, out var list))
                {
                    list = [];
                    index[key] = list;
                }

                if (!list.Contains(group))
                {
                    list.Add(group);
                }
            }
        }

        return index;
    }

    public static string Normalize(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

        var decomposed = input.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        var prevSpace = false;

        foreach (var ch in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(ch))
            {
                if (!prevSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }
                continue;
            }

            prevSpace = false;
            sb.Append(ch switch
            {
                '\u0130' or '\u0131' or 'I' or 'i' => 'i',
                '\u018F' or '\u0259' => 'e', // Ə / ə
                '\u00D6' or '\u00F6' => 'o', // Ö / ö
                '\u00DC' or '\u00FC' => 'u', // Ü / ü
                '\u011E' or '\u011F' => 'g', // Ğ / ğ
                '\u015E' or '\u015F' => 's', // Ş / ş
                '\u00C7' or '\u00E7' => 'c', // Ç / ç
                _ => char.ToLowerInvariant(ch)
            });
        }

        return sb.ToString().Trim();
    }

    public static string? ResolveCategoryFilter(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return null;
        var norm = Normalize(category);
        return CategoryMap.TryGetValue(norm, out var canonical) ? canonical : category.Trim();
    }

    public static IReadOnlyList<IReadOnlyList<string>> ExpandSearchQueryPatterns(string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return [];

        var rawTokens = Tokenize(search);
        if (rawTokens.Count == 0) return [];

        var result = new List<IReadOnlyList<string>>();
        var i = 0;
        while (i < rawTokens.Count)
        {
            if (i + 1 < rawTokens.Count)
            {
                var phraseNorm = $"{Normalize(rawTokens[i])} {Normalize(rawTokens[i + 1])}";
                if (LookupIndex.TryGetValue(phraseNorm, out var phraseGroups))
                {
                    result.Add(BuildPatternsFromGroups(phraseGroups, includeRawToken: null));
                    i += 2;
                    continue;
                }
            }

            result.Add(ExpandSingleTokenPatterns(rawTokens[i]));
            i++;
        }

        return result;
    }

    public static Expression<Func<Product, bool>>? BuildSearchPredicate(string? search)
        => CombineTokenPredicates<Product>(search, pattern => p =>
            EF.Functions.ILike(p.Title, pattern) ||
            EF.Functions.ILike(p.Category, pattern) ||
            (p.Description != null && EF.Functions.ILike(p.Description, pattern)) ||
            (p.Farmer.BusinessProfile != null &&
             (EF.Functions.ILike(p.Farmer.BusinessProfile.BusinessName, pattern) ||
              EF.Functions.ILike(p.Farmer.BusinessProfile.Region, pattern))));

    public static Expression<Func<Product, bool>>? BuildRegionPredicate(string? region)
        => CombineTokenPredicates<Product>(region, pattern => p =>
            p.Farmer.BusinessProfile != null &&
            (EF.Functions.ILike(p.Farmer.BusinessProfile.Region, pattern) ||
             EF.Functions.ILike(p.Farmer.BusinessProfile.Address, pattern)));

    public static Expression<Func<User, bool>>? BuildFarmerRegionPredicate(string? region)
        => CombineTokenPredicates<User>(region, pattern => u =>
            u.BusinessProfile != null &&
            (EF.Functions.ILike(u.BusinessProfile.Region, pattern) ||
             EF.Functions.ILike(u.BusinessProfile.Address, pattern)));

    public static Expression<Func<User, bool>>? BuildFarmerSearchPredicate(string? search)
        => CombineTokenPredicates<User>(search, pattern => u =>
            EF.Functions.ILike(u.FullName, pattern) ||
            (u.BusinessProfile != null && (
                EF.Functions.ILike(u.BusinessProfile.BusinessName, pattern) ||
                EF.Functions.ILike(u.BusinessProfile.Region, pattern))) ||
            u.Products.Any(p => !p.IsDeleted && p.IsActive &&
                (EF.Functions.ILike(p.Title, pattern) || EF.Functions.ILike(p.Category, pattern))));

    public static Expression<Func<BuyerRequest, bool>>? BuildBuyerRequestSearchPredicate(string? search)
        => CombineTokenPredicates<BuyerRequest>(search, pattern => r =>
            EF.Functions.ILike(r.ProductName, pattern) ||
            EF.Functions.ILike(r.Category, pattern) ||
            EF.Functions.ILike(r.Region, pattern) ||
            (r.Notes != null && EF.Functions.ILike(r.Notes, pattern)) ||
            EF.Functions.ILike(r.Buyer.FullName, pattern) ||
            (r.Buyer.BusinessProfile != null &&
             EF.Functions.ILike(r.Buyer.BusinessProfile.BusinessName, pattern)));

    public static Expression<Func<BuyerRequest, bool>>? BuildBuyerRequestRegionPredicate(string? region)
        => CombineTokenPredicates<BuyerRequest>(region, pattern => r =>
            EF.Functions.ILike(r.Region, pattern) ||
            (r.DeliveryAddress != null && EF.Functions.ILike(r.DeliveryAddress, pattern)));

    private static Expression<Func<TEntity, bool>>? CombineTokenPredicates<TEntity>(
        string? rawInput,
        Func<string, Expression<Func<TEntity, bool>>> termPredicateFactory)
    {
        var tokenPatternGroups = ExpandSearchQueryPatterns(rawInput);
        if (tokenPatternGroups.Count == 0) return null;

        Expression<Func<TEntity, bool>>? combined = null;
        foreach (var patterns in tokenPatternGroups)
        {
            Expression<Func<TEntity, bool>>? tokenPredicate = null;
            foreach (var pattern in patterns)
            {
                var termPredicate = termPredicateFactory(pattern);
                tokenPredicate = tokenPredicate is null
                    ? termPredicate
                    : OrElse(tokenPredicate, termPredicate);
            }

            if (tokenPredicate is not null)
            {
                combined = combined is null
                    ? tokenPredicate
                    : AndAlso(combined, tokenPredicate);
            }
        }

        return combined;
    }

    private static List<string> Tokenize(string input)
    {
        var parts = input.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
    }

    private static IReadOnlyList<string> ExpandSingleTokenPatterns(string rawToken)
    {
        var norm = Normalize(rawToken);
        if (string.IsNullOrEmpty(norm))
        {
            return [$"%{rawToken.Trim()}%"];
        }

        var matchedGroups = FindMatchingGroups(norm);
        if (matchedGroups.Count == 0)
        {
            return [$"%{rawToken.Trim()}%"];
        }

        // If the user typed a short word-boundary-only or exact-word-only term (e.g. "nar", "bal", "meyve"),
        // do not emit a raw "%term%" substring pattern that would match unrelated words like "culinary" or "Meyveli".
        var isWordBoundaryOnlyToken = matchedGroups.Any(g =>
            g.SearchTerms.Any(st => (st.WordStartOnly || st.ExactWordOnly) && Normalize(st.Text) == norm));

        return BuildPatternsFromGroups(
            matchedGroups,
            includeRawToken: isWordBoundaryOnlyToken ? null : rawToken.Trim());
    }

    private static List<SynonymGroup> FindMatchingGroups(string norm)
    {
        var matched = new List<SynonymGroup>();

        if (LookupIndex.TryGetValue(norm, out var exactGroups))
        {
            matched.AddRange(exactGroups);
            return matched;
        }

        foreach (var candidate in GetStemCandidates(norm))
        {
            if (LookupIndex.TryGetValue(candidate, out var groups))
            {
                foreach (var g in groups)
                {
                    if (!matched.Contains(g))
                    {
                        matched.Add(g);
                    }
                }
            }
        }

        if (matched.Count == 0 && norm.Length >= 4)
        {
            foreach (var (key, groups) in LookupIndex)
            {
                if (key.StartsWith(norm, StringComparison.Ordinal))
                {
                    foreach (var g in groups)
                    {
                        if (!matched.Contains(g))
                        {
                            matched.Add(g);
                        }
                    }
                }
            }
        }

        // Typo-tolerant fuzzy vocabulary match (handles missing/extra/swapped/wrong letters in EN & AZ)
        if (matched.Count == 0 && norm.Length >= 3)
        {
            var candidates = GetStemCandidates(norm).ToList();
            double bestScore = 0;
            var scoredGroups = new List<(SynonymGroup Group, double Score)>();

            foreach (var (key, groups) in LookupIndex)
            {
                if (key.Contains(' ')) continue;

                double keyBest = 0;
                foreach (var cand in candidates)
                {
                    var s = ComputeFuzzyTokenScore(cand, key);
                    if (s > keyBest) keyBest = s;
                }

                if (keyBest > 0)
                {
                    if (keyBest > bestScore) bestScore = keyBest;
                    foreach (var g in groups)
                    {
                        scoredGroups.Add((g, keyBest));
                    }
                }
            }

            if (bestScore > 0)
            {
                var threshold = Math.Max(0.60, bestScore - 0.05);
                foreach (var item in scoredGroups
                    .Where(x => x.Score >= threshold)
                    .OrderByDescending(x => x.Score))
                {
                    if (!matched.Contains(item.Group))
                    {
                        matched.Add(item.Group);
                        if (matched.Count >= 2) break;
                    }
                }
            }
        }

        return matched;
    }

    public static int DamerauLevenshteinDistance(string a, string b)
    {
        if (string.Equals(a, b, StringComparison.Ordinal)) return 0;
        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;

        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                var min = Math.Min(
                    Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                    d[i - 1, j - 1] + cost);

                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    min = Math.Min(min, d[i - 2, j - 2] + 1);
                }

                d[i, j] = min;
            }
        }

        return d[a.Length, b.Length];
    }

    public static bool IsOrderedSubsequence(string shorter, string longer)
    {
        if (shorter.Length == 0 || shorter.Length > longer.Length) return false;
        var si = 0;
        for (var li = 0; li < longer.Length && si < shorter.Length; li++)
        {
            if (shorter[si] == longer[li]) si++;
        }
        return si == shorter.Length;
    }

    /// <summary>
    /// Computes a similarity score in [0, 1] between a normalized query token and a normalized target word,
    /// returning 0 when the two tokens are not a credible typo match.
    /// </summary>
    public static double ComputeFuzzyTokenScore(string queryNorm, string targetNorm)
    {
        if (string.IsNullOrEmpty(queryNorm) || string.IsNullOrEmpty(targetNorm)) return 0;
        if (queryNorm == targetNorm) return 1.0;

        var qLen = queryNorm.Length;
        var tLen = targetNorm.Length;
        if (qLen < 3 || tLen < 3) return 0;

        var maxLen = Math.Max(qLen, tLen);
        var minLen = Math.Min(qLen, tLen);
        if (maxLen - minLen > 4) return 0;

        var sameFirst = queryNorm[0] == targetNorm[0];
        var dist = DamerauLevenshteinDistance(queryNorm, targetNorm);
        var isSubseq = qLen < tLen && IsOrderedSubsequence(queryNorm, targetNorm);

        var maxAllowedDist = qLen switch
        {
            3 => sameFirst ? 1 : 0,
            4 => sameFirst ? 1 : (tLen <= 5 ? 1 : 0),
            5 or 6 => sameFirst ? 2 : 1,
            _ => sameFirst ? (isSubseq ? 3 : 2) : 2
        };

        if (dist > maxAllowedDist) return 0;

        // Avoid short words accidentally matching much longer unrelated words
        if (qLen <= 4 && tLen > qLen + 2) return 0;
        if (!sameFirst && dist >= 2 && maxLen <= 6) return 0;

        var similarity = 1.0 - (double)dist / maxLen;
        if (sameFirst) similarity += 0.06;
        if (isSubseq) similarity += 0.08;
        if (queryNorm[^1] == targetNorm[^1]) similarity += 0.03;

        return similarity >= 0.60 ? Math.Min(0.99, similarity) : 0;
    }

    /// <summary>
    /// Scores how well a free-text search query matches a product's or farmer's searchable fields using
    /// exact, synonym, and fuzzy token matching. Used as a fallback when strict SQL ILIKE finds 0 matches.
    /// </summary>
    public static double ComputeFuzzyRecordScore(string? search, params string?[] fields)
    {
        if (string.IsNullOrWhiteSpace(search)) return 0;
        var queryTokens = Tokenize(search).Select(Normalize).Where(t => t.Length >= 2).ToList();
        if (queryTokens.Count == 0) return 0;

        var fieldWords = new List<string>();
        foreach (var field in fields)
        {
            if (string.IsNullOrWhiteSpace(field)) continue;
            foreach (var w in Tokenize(field))
            {
                var nw = Normalize(w);
                if (nw.Length >= 2) fieldWords.Add(nw);
            }
        }
        if (fieldWords.Count == 0) return 0;

        double totalScore = 0;
        foreach (var qToken in queryTokens)
        {
            // Expand token via synonym/fuzzy vocabulary too
            var expandedTargets = new HashSet<string>(StringComparer.Ordinal) { qToken };
            foreach (var g in FindMatchingGroups(qToken))
            {
                foreach (var st in g.SearchTerms)
                {
                    var n = Normalize(st.Text);
                    if (!string.IsNullOrEmpty(n)) expandedTargets.Add(n);
                }
            }

            double tokenBest = 0;
            foreach (var word in fieldWords)
            {
                foreach (var target in expandedTargets)
                {
                    if (word == target)
                    {
                        tokenBest = 1.0;
                        break;
                    }
                    if (target.Length >= 4 && word.StartsWith(target, StringComparison.Ordinal))
                    {
                        tokenBest = Math.Max(tokenBest, 0.92);
                        continue;
                    }
                    var fuzzy = ComputeFuzzyTokenScore(target, word);
                    if (fuzzy > tokenBest) tokenBest = fuzzy;
                }
                if (tokenBest >= 1.0) break;
            }

            if (tokenBest < 0.60)
            {
                return 0;
            }

            totalScore += tokenBest;
        }

        return totalScore / queryTokens.Count;
    }

    private static IEnumerable<string> GetStemCandidates(string norm)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(string s)
        {
            if (s.Length >= 2) seen.Add(s);
        }

        Add(norm);

        // English plural normalization
        if (norm.EndsWith("ies", StringComparison.Ordinal) && norm.Length > 4)
        {
            Add(norm[..^3] + "y");
        }
        if (norm.EndsWith("es", StringComparison.Ordinal) && norm.Length > 3)
        {
            Add(norm[..^2]);
        }
        if (norm.EndsWith('s') && norm.Length > 3)
        {
            Add(norm[..^1]);
        }

        // Azerbaijani plural/possessive/case suffix stripping
        foreach (var suffix in AzerbaijaniSuffixes)
        {
            if (norm.Length > suffix.Length + 2 && norm.EndsWith(suffix, StringComparison.Ordinal))
            {
                var stem = norm[..^suffix.Length];
                Add(stem);

                // Reverse consonant softening: y -> k (ciyeleyi -> ciyelek), g -> q (sarimsagi -> sarimsaq)
                if (stem.EndsWith('y'))
                {
                    Add(stem[..^1] + "k");
                }
                else if (stem.EndsWith('g'))
                {
                    Add(stem[..^1] + "q");
                }
            }
        }

        return seen;
    }

    private static IReadOnlyList<string> BuildPatternsFromGroups(
        IEnumerable<SynonymGroup> groups,
        string? includeRawToken)
    {
        var patterns = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddPattern(string pattern)
        {
            if (seen.Add(pattern))
            {
                patterns.Add(pattern);
            }
        }

        if (!string.IsNullOrWhiteSpace(includeRawToken))
        {
            AddPattern($"%{includeRawToken}%");
        }

        foreach (var group in groups)
        {
            foreach (var term in group.SearchTerms)
            {
                if (term.ExactWordOnly)
                {
                    AddPattern(term.Text);
                    AddPattern($"{term.Text} %");
                    AddPattern($"% {term.Text}");
                    AddPattern($"% {term.Text} %");
                    AddPattern($"% {term.Text},%");
                    AddPattern($"% {term.Text}.%");
                    AddPattern($"%({term.Text})%");
                }
                else if (term.WordStartOnly)
                {
                    AddPattern($"{term.Text}%");
                    AddPattern($"% {term.Text}%");
                    AddPattern($"%({term.Text}%");
                    AddPattern($"%-{term.Text}%");
                    AddPattern($"%/{term.Text}%");
                }
                else
                {
                    AddPattern($"%{term.Text}%");
                }
            }
        }

        return patterns;
    }

    private static Expression<Func<TEntity, bool>> OrElse<TEntity>(
        Expression<Func<TEntity, bool>> left,
        Expression<Func<TEntity, bool>> right)
    {
        var param = left.Parameters[0];
        var replacedRight = new ReplaceParameterVisitor(right.Parameters[0], param).Visit(right.Body);
        return Expression.Lambda<Func<TEntity, bool>>(Expression.OrElse(left.Body, replacedRight), param);
    }

    private static Expression<Func<TEntity, bool>> AndAlso<TEntity>(
        Expression<Func<TEntity, bool>> left,
        Expression<Func<TEntity, bool>> right)
    {
        var param = left.Parameters[0];
        var replacedRight = new ReplaceParameterVisitor(right.Parameters[0], param).Visit(right.Body);
        return Expression.Lambda<Func<TEntity, bool>>(Expression.AndAlso(left.Body, replacedRight), param);
    }

    private sealed class ReplaceParameterVisitor(ParameterExpression source, ParameterExpression target)
        : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node)
            => node == source ? target : base.VisitParameter(node);
    }
}
