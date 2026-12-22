using System.Diagnostics;
using Babel14.Services;
using Xunit;

namespace Babel14.Tests;

/// <summary>A slow older save must not bring back what Clear or Forget took out.</summary>
public sealed class TranslationMemorySaveTests : IDisposable
{
    private static readonly DateTimeOffset T = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
    private readonly string dir = Path.Combine(Path.GetTempPath(), "babel14-save-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(dir, "translation-memory.json");

    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    private TranslationMemory Full()
    {
        var m = new TranslationMemory(FilePath);
        for (var i = 0; i < TranslationMemory.Capacity; i++)
            m.Remember($"line {i}", "Japanese", Tone.Casual, new string('訳', 400), T.AddSeconds(i));
        return m;
    }

    /// <summary>Starts a save on another thread and returns while it is writing its file.</summary>
    private Task SlowSave(TranslationMemory m)
    {
        var save = Task.Run(m.Save);
        var waited = Stopwatch.StartNew();
        while (!File.Exists(FilePath + ".tmp") && !save.IsCompleted && waited.Elapsed < TimeSpan.FromSeconds(20)) Thread.Yield();
        return save;
    }

    private TranslationMemory Reloaded()
    {
        var m = new TranslationMemory(FilePath);
        m.Load();
        return m;
    }

    [Fact]
    public async Task ClearWinsOverASaveThatStartedEarlier()
    {
        var m = Full();
        var older = SlowSave(m);
        m.Clear();
        m.Save();
        await older;
        Assert.Equal(0, Reloaded().Count);
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public async Task ForgetWinsOverASaveThatStartedEarlier()
    {
        var m = Full();
        var older = SlowSave(m);
        Assert.True(m.Forget("line 7", "Japanese", (int)Tone.Casual));
        m.Save();
        await older;
        var back = Reloaded();
        Assert.Equal(TranslationMemory.Capacity - 1, back.Count);
        Assert.Null(back.Lookup("line 7", "Japanese", Tone.Casual, T));
    }

    [Fact]
    public async Task ClearDoesNotWaitForTheDisk()
    {
        // Several tries, since a fast disk can finish first by chance; if Clear waited, no try could pass.
        for (var i = 0; i < 5; i++)
        {
            var m = Full();
            var older = SlowSave(m);
            m.Clear();
            var overlapped = !older.IsCompleted;
            await older;
            if (overlapped) return;
        }
        Assert.Fail("Clear never returned while a save was running");
    }

    [Fact]
    public void AFailedSaveLeavesNoCopyBehindAndIsTriedAgain()
    {
        var m = new TranslationMemory(FilePath);
        m.Remember("hello", "Japanese", Tone.Casual, "やあ", T);
        Directory.CreateDirectory(FilePath); // a folder in the file's place: the final move fails
        m.Save();
        Assert.False(File.Exists(FilePath + ".tmp"));
        Directory.Delete(FilePath);
        m.Save();
        Assert.Equal(1, Reloaded().Count);
    }
}
