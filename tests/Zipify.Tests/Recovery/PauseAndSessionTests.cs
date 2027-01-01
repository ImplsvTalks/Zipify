using Zipify.Recovery.Engine;
using Zipify.Recovery.Models;
using Zipify.Recovery.Persistence;

namespace Zipify.Tests.Recovery;

public class PauseAndSessionTests
{
    [Fact]
    public async Task PauseControl_blocks_until_resumed()
    {
        var control = new PauseControl();
        Assert.False(control.IsPaused);

        // Not paused: completes immediately.
        await control.WaitIfPausedAsync();

        control.Pause();
        Assert.True(control.IsPaused);

        var waiter = control.WaitIfPausedAsync();
        Assert.False(waiter.IsCompleted); // blocked while paused

        control.Resume();
        Assert.False(control.IsPaused);
        await waiter; // now released
    }

    [Fact]
    public async Task PauseControl_wait_honors_cancellation()
    {
        var control = new PauseControl();
        control.Pause();
        using var cts = new CancellationTokenSource();
        var waiter = control.WaitIfPausedAsync(cts.Token);

        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiter);
    }

    [Fact]
    public async Task Session_round_trips_through_the_json_store()
    {
        var store = new JsonRecoverySessionStore();
        var config = new AttackConfig(
            AttackKind.Mask, null,
            new MaskAttackConfig(CharsetFlags.Lowercase | CharsetFlags.Digits, "!", 2, 6),
            DegreeOfParallelism: 8);
        var session = new RecoverySession(
            Guid.NewGuid(), "C:/archives/mine.7z", config,
            ResumeToken: "123456", Tried: 123456, ElapsedTicks: TimeSpan.FromMinutes(5).Ticks,
            SavedAtUtc: DateTimeOffset.UtcNow);

        var path = Path.Combine(Path.GetTempPath(), $"zipify_sess_{Guid.NewGuid():N}.json");
        try
        {
            await store.SaveAsync(session, path);
            var loaded = await store.LoadAsync(path);

            Assert.Equal(session.SessionId, loaded.SessionId);
            Assert.Equal(session.ArchivePath, loaded.ArchivePath);
            Assert.Equal(session.ResumeToken, loaded.ResumeToken);
            Assert.Equal(session.Tried, loaded.Tried);
            Assert.Equal(AttackKind.Mask, loaded.Config.Kind);
            Assert.Equal(2, loaded.Config.Mask!.MinLength);
            Assert.Equal(CharsetFlags.Lowercase | CharsetFlags.Digits, loaded.Config.Mask!.Charset);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Saved_session_never_contains_a_password_field()
    {
        // Guard the offline/no-secrets contract: the serialized session has no password material.
        var store = new JsonRecoverySessionStore();
        var config = new AttackConfig(AttackKind.Dictionary,
            new DictionaryAttackConfig(null, true, WordRules.None), null, 4);
        var session = new RecoverySession(Guid.NewGuid(), "a.zip", config, "0", 0, 0, DateTimeOffset.UtcNow);

        var path = Path.Combine(Path.GetTempPath(), $"zipify_sess_{Guid.NewGuid():N}.json");
        try
        {
            await store.SaveAsync(session, path);
            var json = await File.ReadAllTextAsync(path);
            Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        }
        finally { File.Delete(path); }
    }
}
