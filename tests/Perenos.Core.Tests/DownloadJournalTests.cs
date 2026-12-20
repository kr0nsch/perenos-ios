using Perenos.Core.Transfer;

namespace Perenos.Core.Tests;

public class DownloadJournalTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"perenos-journal-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, true);
    }

    [Fact]
    public void PendingListsOnlyStagedDataAndDropsEntriesAfterCompletion()
    {
        Directory.CreateDirectory(_dir);
        var interrupted = Path.Combine(_dir, "a.ipa");
        var completed = Path.Combine(_dir, "b.ipa");
        var empty = Path.Combine(_dir, "c.ipa");
        File.WriteAllText(interrupted + ".tmp", "partial");
        File.WriteAllText(completed, "x");

        DownloadJournal.Record(_dir, new PendingDownload(1, "app.a", "A", "1.0", null, interrupted));
        DownloadJournal.Record(_dir, new PendingDownload(2, "app.b", "B", "2.0", null, completed));
        DownloadJournal.Record(_dir, new PendingDownload(3, "app.c", "C", "3.0", null, empty));

        Assert.Equal(["app.a", "app.b"], DownloadJournal.Pending(_dir).Select(entry => entry.BundleId));

        DownloadJournal.Complete(_dir, interrupted);
        DownloadJournal.Complete(_dir, completed);
        Assert.Empty(DownloadJournal.Pending(_dir));
    }

    [Fact]
    public void RecordReplacesSameTarget()
    {
        Directory.CreateDirectory(_dir);
        var target = Path.Combine(_dir, "a.ipa");
        File.WriteAllText(target + ".tmp", "partial");
        DownloadJournal.Record(_dir, new PendingDownload(1, "app.a", "A", "1.0", null, target));
        DownloadJournal.Record(_dir, new PendingDownload(1, "app.a", "A", "1.1", "999", target));

        var pending = DownloadJournal.Pending(_dir);
        Assert.Single(pending);
        Assert.Equal("1.1", pending[0].Version);
        Assert.Equal("999", pending[0].ExternalVersionId);
    }

    [Fact]
    public void NullEntriesDoNotHideOtherInterruptedDownloadsOrCrashTheApp()
    {
        Directory.CreateDirectory(_dir);
        var file = Path.Combine(_dir, ".perenos-downloads.json");
        File.WriteAllText(file, """[null, {}, {"AppId": 2, "TargetPath": null}]""");
        var target = Path.Combine(_dir, "app.ipa");
        File.WriteAllText(target + ".tmp", "partial");
        DownloadJournal.Record(_dir, new PendingDownload(1, "app.a", "A", "1.0", "123", target));
        Assert.Equal(1, Assert.Single(DownloadJournal.Pending(_dir)).AppId);
        Assert.Empty(Directory.GetFiles(_dir, ".perenos-downloads.json.*.tmp"));
    }

    [Fact]
    public void ConcurrentJournalChangesPreserveAllEntries()
    {
        Parallel.For(0, 30, id =>
        {
            var path = Path.Combine(_dir, $"{id}.ipa");
            DownloadJournal.Record(_dir, new PendingDownload(id, "app.a", "A", "1", null, path));
            if (id % 2 == 0)
                DownloadJournal.Complete(_dir, path);
        });

        Assert.Equal(Enumerable.Range(0, 30).Where(i => i % 2 != 0).Select(i => (long)i), DownloadJournal.Load(_dir).Select(e => e.AppId).Order());
    }

    [Fact]
    public void DamagedJournalIsPreservedWhileNewDownloadsCanStillResume()
    {
        Directory.CreateDirectory(_dir);
        var damaged = Path.Combine(_dir, ".perenos-downloads.json");
        File.WriteAllText(damaged, "{truncated");
        var target = Path.Combine(_dir, "new.ipa");
        File.WriteAllText(target + ".tmp", "partial");
        DownloadJournal.Record(_dir, new PendingDownload(7, "app", "App", "1.0", "7", target));
        Assert.False(DownloadJournal.TryLoad(_dir, out var recoverable));
        Assert.Equal(7, Assert.Single(recoverable).AppId);
        Assert.Equal(target, Assert.Single(DownloadJournal.Pending(_dir)).TargetPath);
        DownloadJournal.Complete(_dir, target);
        Assert.Empty(DownloadJournal.Load(_dir));
        Assert.Equal("{truncated", File.ReadAllText(damaged));
    }

    [Fact]
    public void MissingOrCorruptJournalIsEmpty()
    {
        Assert.Empty(DownloadJournal.Pending(_dir));
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, ".perenos-downloads.json"), "{not json");
        Assert.Empty(DownloadJournal.Pending(_dir));
    }
}
