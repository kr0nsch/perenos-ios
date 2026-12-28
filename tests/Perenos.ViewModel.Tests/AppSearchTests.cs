using Perenos.Core.Catalog;
using Perenos.Core.Devices;
using Perenos.Core.Ipatool;
using Perenos.Core.Library;
using Perenos.Core.Storefront;
using Perenos.ViewModels;

namespace Perenos.ViewModel.Tests;

public sealed class AppSearchTests
{
    [Theory]
    [InlineData("  АЛЬФА   банк  ")]
    [InlineData("альфабанк")]
    [InlineData("банк альфа")]
    [InlineData("банк\tУчЕТ")]
    [InlineData("учёт-онлайн")]
    [InlineData("онлайн  alpha студия")]
    [InlineData("бюро учёт")]
    [InlineData("раннее имя")]
    public void WordsCanSpanNameDeveloperServiceAndAliasInAnyOrder(string query)
    {
        Assert.True(Service().Matches(query));
    }

    [Theory]
    [InlineData("альфа погода")]
    [InlineData("банкнет")]
    [InlineData("онлайнстудия")]
    [InlineData("  ---  ")]
    public void AllWordsMustMatchAndOneWordCannotSpanUnrelatedFields(string query)
    {
        Assert.False(Service().Matches(query));
    }

    [Fact]
    public void FilteringIsIndependentOfWhetherTheUserTypedYoOrYe()
    {
        Assert.True(Item("Ёлка").Matches("елка"));
        Assert.True(Item("Елка").Matches("ЁЛКА"));
        Assert.True(Item("Сбер Банк").Matches("сбер-банк"));
        Assert.True(Item("Сбер Банк").Matches("сбербанк"));
    }

    [Theory]
    [InlineData("c,th", "СберБанк Онлайн")]
    [InlineData("СРФЕПЗЕ", "ChatGPT")]
    [InlineData("fkmaf ,fyr", "Альфа-Банк")]
    public void TriesTheOtherLayoutIfThereAreNoDirectMatches(string query, string name)
    {
        var items = new[] { Item("Maps"), Item(name) };
        var match = AppItemViewModel.CreateMatcher(query, items);
        Assert.Same(items[1], Assert.Single(items, item => match(item)));
    }

    [Fact]
    public void ARealSearchResultSuppressesTheAlternateKeyboardLayoutAcrossTheList()
    {
        var items = new[] { Item("СберБанк"), Item("C,TH") };
        var match = AppItemViewModel.CreateMatcher("c,th", items);
        Assert.Same(items[1], Assert.Single(items, item => match(item)));
        Assert.False(Item("VK").Matches("мл"));
        Assert.False(Item("Сбер Банк").Matches("c,th банк"));
    }

    [Fact]
    public void IdentifiersStayLiteralAndReissuesWithTheSameNameRemainDistinct()
    {
        var items = new[] { Item("Budget", 6499320220), Item("Budget", 6636482626) };
        foreach (var query in new[] { "6499320220", "id6499320220", "https://apps.apple.com/ru/app/budget/id6499320220?l=ru" })
        {
            var match = AppItemViewModel.CreateMatcher(query, items);
            Assert.Same(items[0], Assert.Single(items, item => match(item)));
        }

        Assert.True(items[0].Matches("  COM.EXAMPLE.my-app  "));
        Assert.False(items[0].Matches("com.example.myapp"));
        Assert.True(items[0].Matches("owner-name@example.COM"));
        Assert.False(items[0].Matches("ownername@example.com"));
        Assert.False(items[0].Matches("owner example"));
        var empty = AppItemViewModel.CreateMatcher("   ", items);
        Assert.All(items, item => Assert.True(empty(item)));
    }

    private enum Source { Restore, Transfer, Library }

    private const long Vk = 564177498;
    private const long Vkusnyashka = 6812868768;
    private const long Alfa = 353127685;
    private const long Cashliner = 6449499210;
    private const long Sber = 492224193;
    private const long SbolRu = 1631810724;
    private const long SbolEn = 6446776885;

    [Theory]
    [InlineData("ВК", Vk)]
    [InlineData("VK", Vk)]
    [InlineData("вконтаке", Vk)]
    [InlineData("ВКонтакте", Vk)]
    [InlineData("Вкусняшка", Vk)]
    [InlineData("Альфа Банк", Alfa)]
    [InlineData("Cashliner", Alfa)]
    [InlineData("сбер", Sber)]
    [InlineData("СБОЛ", Sber)]
    [InlineData("SBOL", Sber)]
    [InlineData("СберБанк Онлайн", Sber)]
    public void EitherServiceOrReissueNameFindsTheWholeFamilyInEveryFlow(string query, long original)
    {
        long[] family = original switch
        {
            Vk => [Vk, Vkusnyashka],
            Alfa => [Alfa, Cashliner, 6746730236], // Kluch
            Sber => [Sber, SbolRu, SbolEn, 6499320220], // Бюджет Онлайн
            _ => throw new ArgumentOutOfRangeException(nameof(original)),
        };

        foreach (var source in Enum.GetValues<Source>())
        {
            var expected = family.Select(id => CatalogItem(id, source)).ToArray();
            var delivery = Item("Доставка");
            var betting = Item("Ставки");
            var market = CatalogItem(1166642457, source); // СберМаркет is a valid direct match for «сбер».
            AppItemViewModel[] all = [.. expected, delivery, betting, market];
            var match = AppItemViewModel.CreateMatcher(query, all);

            Assert.All(expected, row => Assert.True(match(row), $"{source}: {query} → {row.Name}"));
            Assert.False(match(delivery));
            Assert.False(match(betting));
            if (query == "сбер")
                Assert.True(match(market));
        }
    }

    [Theory]
    [InlineData("ВКонтакте", Vkusnyashka)]
    [InlineData("Вкусняшка", Vk)]
    [InlineData("Альфа Банк", Cashliner)]
    [InlineData("Cashliner", Alfa)]
    [InlineData("СберБанк Онлайн", SbolEn)]
    [InlineData("СБОЛ", Sber)]
    [InlineData("SBOL", SbolRu)]
    [InlineData("Тинькофф", 6785551921)]
    [InlineData("tinkoff", 6451046063)]
    [InlineData("т банк", 6785551921)]
    [InlineData("vtb", 6755773033)]
    [InlineData("Промсвязьбанк", 6443545473)]
    [InlineData("рсхб", 6760112867)]
    [InlineData("ГПБ", 6739004924)]
    [InlineData("Халва", 6745510393)]
    public void MissingSiblingsDoNotPreventResolutionByStoreId(string query, long presentId)
    {
        foreach (var source in new[] { Source.Transfer, Source.Library })
        {
            var row = CatalogItem(presentId, source);
            Assert.Null(row.Restore);
            var match = AppItemViewModel.CreateMatcher(query, [row]);
            Assert.True(match(row), $"{source}: {query} → {row.Name}");
        }
    }

    [Fact]
    public void EveryUnambiguousCatalogAliasFindsAllReissuesByStoreId()
    {
        var entries = RussianServiceCatalog.LoadDefault();
        var rows = entries.Select(entry => Item("iPhone", entry.AppId)).ToArray();
        var index = ServiceNameIndex.Default;
        foreach (var group in entries.GroupBy(entry => entry.Family, StringComparer.OrdinalIgnoreCase))
        {
            var familyIds = group.Select(entry => entry.AppId).ToHashSet();
            if (familyIds.Count < 2) continue;
            foreach (var name in group.Select(entry => entry.Alias).OfType<string>().Append(group.Key).Distinct())
            {
                if (!string.Equals(index.Resolve(ServiceNameIndex.Key(name)), group.Key, StringComparison.OrdinalIgnoreCase))
                    continue;

                var matches = AppItemViewModel.CreateMatcher(name, rows);
                var result = rows.Where(matches).Select(row => row.App.AppStoreId!.Value).ToHashSet();
                Assert.True(familyIds.IsSubsetOf(result), $"Missing a reissue for {group.Key} / {name}");
            }
        }
        Assert.All(rows, row => Assert.False(row.IsSelected));
    }

    [Theory]
    [InlineData("Сбербанк", 492224193, 1631810724, 1313814838)]
    [InlineData("ВТБ", 472951966, 6755773033, 731900147)]
    public void ShortBankNamePrioritizesItsReissuesWithoutMergingUnrelatedServices(
        string query, long original, long reissue, long other)
    {
        foreach (var source in Enum.GetValues<Source>())
        {
            var list = new Results();
            var app = CatalogItem(original, source);
            var alternate = CatalogItem(reissue, source);
            var direct = CatalogItem(other, source);
            list.Load(direct, alternate, app);
            list.SearchText = query;

            Assert.True(list.HasService);
            Assert.True(list.CanNarrowService);
            Assert.Equal(3, list.VisibleCount);
            Assert.Same(direct, list.Visible[^1]);
            list.ToggleServiceCommand.Execute(null);
            Assert.Equal(2, list.VisibleCount);
            Assert.Contains(app, list.Visible);
            Assert.Contains(alternate, list.Visible);
            Assert.DoesNotContain(direct, list.Visible);
            Assert.False(list.HasSelection);
        }
    }

    [Theory]
    [InlineData("Т-Банк")]
    [InlineData("т банк")]
    [InlineData("ТБАНК")]
    [InlineData("T‑Банк")]
    [InlineData("Т-Bank")]
    [InlineData("T Bank")]
    public void SingleLetterBankBrandDoesNotMatchAnyBankContainingTheLetterT(string query)
    {
        var reissue = CatalogItem(6785551921, Source.Transfer);
        var related = Item("Т-Банк ИИ Ассистент");
        var separate = Item("Карта T Bank");
        var rocket = Item("Рокетбанк");
        var otherBank = Item("Авто Финанс Банк");
        var another = Item("ТелеПорт Банк");
        AppItemViewModel[] all = [reissue, related, separate, rocket, otherBank, another];

        var match = AppItemViewModel.CreateMatcher(query, all);

        Assert.Equal([reissue, related, separate], all.Where(match));
        Assert.True(rocket.Matches("банк"));
    }

    [Fact]
    public void ExactIdentifiersOnlyFindTheRequestedReissue()
    {
        foreach (var source in Enum.GetValues<Source>())
        {
            var target = CatalogItem(Cashliner, source);
            AppItemViewModel[] all = [CatalogItem(Alfa, source), target, CatalogItem(6746730236, source)];
            foreach (var query in new[] { "6449499210", "id6449499210", "https://apps.apple.com/ru/app/cashliner/id6449499210", target.App.BundleId.ToUpperInvariant() })
            {
                var match = AppItemViewModel.CreateMatcher(query, all);
                Assert.Same(target, Assert.Single(all, row => match(row)));
            }
        }
    }

    [Fact]
    public void AutomaticSortPromotesPurchasesAndExactReissuesAndRespectsManualSort()
    {
        var list = new Results();
        var purchase = CatalogItem(Sber, Source.Restore);
        var reissue = CatalogItem(SbolRu, Source.Restore, inHistory: false);
        var market = CatalogItem(1166642457, Source.Restore, inHistory: false);
        list.Load(reissue, market, purchase);
        Assert.True(list.IsAutomaticSort);
        Assert.Same(purchase, list.Visible[0]);

        list.SearchText = "СБОЛ";
        Assert.Same(reissue, list.Visible[0]);
        Assert.Same(purchase, list.Visible[1]);
        list.SortMode = AppSortMode.Name;
        Assert.True(list.IsNameSort);
        Assert.False(list.IsAutomaticSort);
        Assert.Equal(list.Visible.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase), list.Visible);
        list.SortMode = AppSortMode.Automatic;
        list.SearchText = "сбер";
        Assert.Equal([purchase, reissue, market], list.Visible);
        Assert.True(list.CanNarrowService);
        list.ToggleServiceCommand.Execute(null);
        Assert.Equal([purchase, reissue], list.Visible);
        list.ToggleSelectAllCommand.Execute(null);
        Assert.False(market.IsSelected);
        list.ToggleMarkedCommand.Execute(null);
        Assert.Empty(list.SearchText);
        list.ToggleMarkedCommand.Execute(null);
        Assert.Equal("сбер", list.SearchText);
        Assert.True(list.OnlyService);
        Assert.Equal([purchase, reissue], list.Visible);
    }

    private sealed class Results : AppListViewModel
    {
        public override string LoadingText => "";
        public override string EmptyText => "";
        protected override bool PrioritizePurchases => true;
        public void Load(params AppItemViewModel[] items) => SetItems([.. items]);
    }

    private static AppItemViewModel CatalogItem(long id, Source source, bool inHistory = true)
    {
        var entry = RussianServiceCatalog.LoadDefault().Single(app => app.AppId == id);
        // Installed and saved copies often expose only the reissue name and a different bundle.
        var name = entry.Alias ?? entry.Name;
        var bundle = $"com.example.ios.{id:x}";
        if (source == Source.Library)
        {
            var saved = new SavedApp("fixture.ipa", bundle, name, "1.0", null, id, null, null, null,
                true, 1, DateTime.UnixEpoch);
            return new AppItemViewModel(saved.ToInstalledApp(), saved);
        }

        var installed = new InstalledApp(bundle, name, "1.0", null, id, null, null, null, null);
        return new AppItemViewModel(installed)
        {
            Restore = source == Source.Restore
                ? new RestorableApp(new OwnedApp(id, bundle, name, "1.0", null), null, true, inHistory, entry)
                : null,
        };
    }

    private static AppItemViewModel Item(string name, long id = 42) =>
        new(new InstalledApp("com.example.my-app", name, "1.0", null, id, null, "owner-name@example.com", null, null));

    private static AppItemViewModel Service()
    {
        var catalog = new RussianServiceApp(42, "org.demo", "Альфа-Банк", "Альфа\u2011Банк",
            "Учёт Онлайн", "other", "Бюро");
        return new AppItemViewModel(new InstalledApp("org.demo", "Alpha", "1.0", "Студия", 42, null, null, null, null))
        {
            Restore = new RestorableApp(new OwnedApp(42, "org.demo", "Раннее имя", "1.0", null),
                null, true, CatalogEntry: catalog),
        };
    }
}
