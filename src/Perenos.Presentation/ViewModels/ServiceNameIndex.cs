using Perenos.Core.Catalog;

namespace Perenos.ViewModels;

/// <summary>Names identify a service for search only. App Store IDs still identify individual packages.</summary>
internal sealed class ServiceNameIndex
{
    private static readonly Lazy<ServiceNameIndex> BuiltIn = new(() => new(RussianServiceCatalog.LoadDefault()));
    public static ServiceNameIndex Default => BuiltIn.Value;

    private readonly Dictionary<long, RussianServiceApp> _byId = [];
    private readonly Dictionary<string, string?> _families = new(StringComparer.Ordinal);

    private ServiceNameIndex(IEnumerable<RussianServiceApp> catalog)
    {
        foreach (var app in catalog)
        {
            if (app.AppId <= 0 || string.IsNullOrWhiteSpace(app.Family) || !_byId.TryAdd(app.AppId, app))
                continue;
            Register(app.Family, app.Family);
            Register(app.Alias, app.Family);
            Register(app.Name, app.Family);
        }

        // Common short names, transliterations and an observed spelling. The catalog supplies the reissues.
        AddNames("ВКонтакте", "вк", "vk", "vkontakte", "вконтаке");
        AddNames("СберБанк Онлайн", "сбер", "sber", "sberbank", "сбер онлайн", "sberbank online", "sber online");
        AddNames("Альфа-Банк", "альфа", "alfa", "alfabank");
        AddNames("Т-Банк", "tbank", "tбанк", "тbank", "тинькофф", "тинькофф банк", "tinkoff", "tinkoff bank");
        AddNames("ВТБ Онлайн", "vtb", "vtb online");
        AddNames("Россельхозбанк", "рсхб", "rshb");
        AddNames("Газпромбанк", "гпб", "gpb", "gazprombank");
        AddNames("ПСБ", "промсвязьбанк", "psb");
        AddNames("Совкомбанк Халва", "совкомбанк", "халва");

        // The catalog also uses these short names for separate apps (e.g. «Сбербанк Идея»).
        // Prefer the banking app for ranking and narrowing. Text matches stay visible in broad search.
        _families["сбербанк"] = "СберБанк Онлайн";
        _families["втб"] = "ВТБ Онлайн";

        void AddNames(string family, params string[] keys)
        {
            foreach (var key in keys) Register(key, family);
        }
    }

    private void Register(string? name, string family)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        var key = Key(name);
        if (key.Length == 0) return;
        // An ambiguous alias must not connect unrelated services.
        if (!_families.TryAdd(key, family) && !string.Equals(_families[key], family, StringComparison.OrdinalIgnoreCase))
            _families[key] = null;
    }

    public static string Key(string value) => string.Concat(value.Where(c => !AppItemViewModel.IsSeparator(c)))
        .ToLowerInvariant().Replace('ё', 'е');

    public RussianServiceApp? Find(long? id) => id is > 0 ? _byId.GetValueOrDefault(id.Value) : null;

    public string? Resolve(string key) => _families.GetValueOrDefault(key);

    public static ServiceNameIndex For(IEnumerable<RussianServiceApp> current)
    {
        var entries = current.ToList();
        return entries.Count == 0 ? Default : new(entries.Concat(RussianServiceCatalog.LoadDefault()));
    }
}
