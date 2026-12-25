using TrialsOverlay.Core;

namespace TrialsOverlay.App;

/// <summary>
/// The self-update (spec "A. Self-update", App), driven from one place in <see cref="OnlineAccess"/> and created only for
/// a build that updates itself (<see cref="OnlineFlow.SelfUpdates"/>): when an ok session answer names a newer release,
/// the update bar says it is downloading (no button) and the zip downloads in the background through
/// <see cref="ServiceClient"/> (the info, then every chunk in order), is checked (the total size, the SHA-256 and the
/// release signature, <see cref="UpdateSignature"/>) and staged by <see cref="DataFolder.StageUpdate"/>; then the bar
/// says it is ready (Şimdi yeniden başlat). A release already staged for this folder shows the ready bar right away.
/// When this exe cannot be replaced (<see cref="DataFolder.CanApply"/>) nothing downloads and the bar offers İndir (the
/// browser, as in 1.1.0). A failed check or an unexpected exception gives up on that version for the rest of the run
/// and the bar then offers İndir; a network failure never does (<see cref="OnlineFlow.GivesUp"/>): the bar keeps saying
/// it is downloading and the next session check resumes at the first missing chunk (<see cref="PartialDownload"/>, the
/// chunks kept in memory for the run). Runs on the UI thread with
/// await; the checks and the staging run on the thread pool, and nothing they throw escapes. The one type that hashes
/// and verifies signatures (the guard ties SHA256.HashData and the ECDsa calls to it).
/// </summary>
internal sealed class AutoUpdater : IDisposable
{
    readonly ServiceClient _client;
    UpdateBar _bar;
    readonly AppVersion _own;
    // True while the gate is open: only then may the bar show.
    readonly Func<bool> _canShow;
    // The newer release the last ok session answer named.
    AppVersion? _offered;
    // The version whose download runs.
    AppVersion? _downloading;
    // Put in place by Şimdi yeniden başlat this run (the restart itself failed): the new exe runs at the next start.
    AppVersion? _applied;
    // Şimdi yeniden başlat could not put it in place: İndir for the rest of this run.
    AppVersion? _applyFailed;
    // Given up for the rest of this run (a failed check, an unexpected exception, or an earlier apply that did not bring
    // it): İndir only, nothing downloads again.
    AppVersion? _gaveUp;
    // The chunks of the release being downloaded, kept across attempts this run (review I2): after a network failure the
    // next session check resumes at the first missing chunk. Dropped for another release, once its checks have run (staged
    // or failed) and when its version is given up.
    PartialDownload? _kept;
    bool _disposed;

    public AutoUpdater(ServiceClient client, UpdateBar bar, AppVersion own, Func<bool> canShow)
    {
        _client = client;
        _bar = bar;
        _own = own;
        _canShow = canShow;
    }

    /// <summary>
    /// The bar to drive from now on (a theme switch replaced the shell, <see cref="ShellSetup.Rebuild"/>); the new shell's bar already
    /// shows what the old one did (<see cref="UpdateBar.CopyTo"/>).
    /// </summary>
    public void UseBar(UpdateBar bar) => _bar = bar;

    /// <summary>After every ok session answer with the gate open: the newer release it names (null: no bar).</summary>
    public void Offer(AppVersion? newer, SessionData session)
    {
        if (_disposed) return;
        _offered = newer is { } n && n > _own ? n : null;
        // The kept chunks of a release no longer offered go (a newer one came out, or none is offered).
        if (_kept is { } held && held.Info.Version != _offered) _kept = null;
        if (_offered is not { } version)
        {
            _bar.HideBar();
            return;
        }
        if (version == _applied)
        {
            _bar.ShowReady(version.ToString());
            return;
        }
        // A failed apply leaves the staged files as they were: nothing to download again this run. An exe that cannot be
        // replaced (renamed, or not run from its folder) never gets the ready bar, and nothing downloads for it.
        var mayInstall = version != _applyFailed && version != _gaveUp && DataFolder.CanApply();
        if (mayInstall)
        {
            switch (DataFolder.Staging(version))
            {
                case StagedState.Ready:
                    _bar.ShowReady(version.ToString());
                    return;
                case StagedState.Applied:
                    // Staged for this folder and its exe already put in place, yet this run is older: that apply did not
                    // bring the version (or the exe was taken away). Downloading again would only repeat it.
                    _gaveUp = version;
                    mayInstall = false;
                    break;
            }
        }
        if (!mayInstall)
        {
            _bar.Show(version.ToString());
            return;
        }
        _bar.ShowDownloading(version.ToString());
        if (_downloading is null) Download(session, version);
    }

    // The download of this version was given up for the run: the browser download (İndir) is the way left.
    void GiveUp(AppVersion version)
    {
        _gaveUp = version;
        _kept = null;
        if (!_disposed && _offered == version && _canShow()) _bar.Show(version.ToString());
    }

    /// <summary>
    /// Şimdi yeniden başlat: puts the ready release's exe in place (<see cref="DataFolder.ApplyStagedExe"/>). True when it
    /// is in place; false when it could not be (the bar goes back to İndir for the rest of this run).
    /// </summary>
    public bool ApplyForRestart()
    {
        if (_disposed || _offered is not { } version) return false;
        if (version == _applied) return true;
        if (DataFolder.ApplyStagedExe(version))
        {
            _applied = version;
            return true;
        }
        _applyFailed = version;
        if (_canShow()) _bar.Show(version.ToString());
        return false;
    }

    async void Download(SessionData session, AppVersion version)
    {
        _downloading = version;
        try
        {
            var info = await _client.UpdateInfoAsync(session);
            if (_disposed) return;
            if (info is null)
            {
                Failed(version, UpdateFailure.Network);
                return;
            }
            // Another release than the bar names (one came out meanwhile): the next session check names it.
            if (info.Version != version) return;
            // The chunks an earlier attempt of this release received stay (same version, size, layout and SHA-256): this
            // attempt resumes at the first missing one. Another release starts over.
            var download = _kept = PartialDownload.For(_kept, info);
            while (download.Next is { } i)
            {
                // Exactly info.ChunkLength(i) bytes or null.
                var chunk = await _client.UpdateChunkAsync(session, info, i);
                if (_disposed) return;
                if (chunk is null)
                {
                    // The chunks so far stay: the next session check resumes here.
                    Failed(version, UpdateFailure.Network);
                    return;
                }
                if (!download.Add(chunk))
                {
                    Failed(version, UpdateFailure.Check);
                    return;
                }
            }
            var zip = download.Zip;
            // Off the UI thread: the hash of up to 64 MiB, the signature, the staging writes (all total) and the check that
            // the staging is there afterwards (an antivirus may take the new exe away at once). Over the whole zip, as before.
            var staged = download.Complete && await Task.Run(() =>
                info.MatchesDigest(System.Security.Cryptography.SHA256.HashData(zip)) && Signed(info)
                && DataFolder.StageUpdate(version, info.Sha256, zip) && DataFolder.IsStaged(version));
            // Staged or failed, these chunks are done with: a staged release is not downloaded again, and a failed check
            // must not resume from the same bytes.
            if (ReferenceEquals(_kept, download)) _kept = null;
            if (!staged)
            {
                // The same bytes fail the same way every time: no new download of this version this run.
                Failed(version, UpdateFailure.Check);
                return;
            }
            if (!_disposed && _offered == version && _canShow()) _bar.ShowReady(version.ToString());
        }
        catch (Exception)
        {
            // Nothing reaches the dispatcher. Unexpected, so likely to repeat: this version is given up, İndir shows.
            Failed(version, UpdateFailure.Unexpected);
        }
        finally
        {
            _downloading = null;
        }
    }

    // A failed download: given up for the run when OnlineFlow.GivesUp says so (İndir). A network failure is not: the bar
    // keeps saying it is downloading and the next session check tries again.
    void Failed(AppVersion version, UpdateFailure failure)
    {
        if (OnlineFlow.GivesUp(failure)) GiveUp(version);
    }

    // The release signature (spec "A. Self-update", Signing): the version and the zip's SHA-256, signed offline with the
    // release key, verified with its public half (UpdateSignature). Any failure is no.
    static bool Signed(UpdateInfo info)
    {
        try
        {
            using var key = System.Security.Cryptography.ECDsa.Create();
            var publicKey = UpdateSignature.PublicKey();
            key.ImportSubjectPublicKeyInfo(publicKey, out var read);
            return read == publicKey.Length
                && key.VerifyData(UpdateSignature.Message(info.Version, info.Sha256), info.SignatureBytes(), System.Security.Cryptography.HashAlgorithmName.SHA256);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Stops showing anything; a download on the way ends at its next step (the client is disposed with OnlineAccess).</summary>
    public void Dispose() => _disposed = true;
}
