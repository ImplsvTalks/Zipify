using Zipify.App.Converters;
using Zipify.App.Services;
using Zipify.Recovery.Abstractions;
using Zipify.Recovery.Analysis;
using Zipify.Recovery.Engine;
using Zipify.Recovery.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Zipify.App.ViewModels;

/// <summary>The three recovery strategies the UI offers.</summary>
public enum RecoveryAttackMode { Dictionary, Mask, Hybrid }

/// <summary>
/// Drives the Password Recovery tool. The attack cannot start until the user acknowledges the
/// ownership/authorization notice. Runs entirely locally (see Recovery DESIGN_NOTES.md).
/// </summary>
public sealed partial class RecoveryViewModel : ObservableObject
{
    private readonly ICandidateGeneratorFactory _generators;
    private readonly IPasswordVerifierFactory _verifiers;
    private readonly IRecoverySessionStore _sessions;
    private readonly IFileDialogService _files;
    private readonly IDialogService _dialogs;

    private RecoveryEngine? _engine;
    private PauseControl? _pause;
    private CancellationTokenSource? _cts;
    private RecoverySession? _resumeFrom;

    public RecoveryViewModel(
        ICandidateGeneratorFactory generators,
        IPasswordVerifierFactory verifiers,
        IRecoverySessionStore sessions,
        IFileDialogService files,
        IDialogService dialogs)
    {
        _generators = generators;
        _verifiers = verifiers;
        _sessions = sessions;
        _files = files;
        _dialogs = dialogs;
        RecomputeEstimate();
    }

    // --- authorization gate ---
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private bool _authorizationAcknowledged;

    // --- target + mode ---
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    [NotifyCanExecuteChangedFor(nameof(BenchmarkCommand))]
    private string? _archivePath;
    public string ArchiveName => ArchivePath is null ? "(no archive selected)" : System.IO.Path.GetFileName(ArchivePath);
    partial void OnArchivePathChanged(string? value) => OnPropertyChanged(nameof(ArchiveName));

    [ObservableProperty] private RecoveryAttackMode _mode = RecoveryAttackMode.Dictionary;
    public bool AttackIsDictionary => Mode == RecoveryAttackMode.Dictionary;
    public bool AttackIsMask => Mode == RecoveryAttackMode.Mask;
    public bool AttackIsHybrid => Mode == RecoveryAttackMode.Hybrid;
    // The Dictionary options are also the base-word source for a Hybrid attack, so show them in both.
    public bool ShowDictionaryOptions => AttackIsDictionary || AttackIsHybrid;
    partial void OnModeChanged(RecoveryAttackMode value)
    {
        OnPropertyChanged(nameof(AttackIsDictionary));
        OnPropertyChanged(nameof(AttackIsMask));
        OnPropertyChanged(nameof(AttackIsHybrid));
        OnPropertyChanged(nameof(ShowDictionaryOptions));
        RecomputeEstimate();
    }

    // --- dictionary options ---
    [ObservableProperty] private string? _wordlistPath;
    [ObservableProperty] private bool _includeBuiltInList = true;
    // Default to the most thorough dictionary attack: every mangling rule on. The rules now
    // compose (see WordRuleEngine), so this tries each word plus its case / leet / reverse /
    // number-suffix combinations. The user can switch rules off to go faster.
    [ObservableProperty] private bool _ruleAppendDigits = true;
    [ObservableProperty] private bool _ruleAppendNumbers = true;
    [ObservableProperty] private bool _ruleCapitalize = true;
    [ObservableProperty] private bool _ruleLeetspeak = true;
    [ObservableProperty] private bool _ruleReverse = true;
    [ObservableProperty] private bool _ruleAppendSymbols = true;
    // Bundled libraries: names + materials + dates, and mixing them together. Both default on
    // so an out-of-the-box run tries "every possibility" the bundled corpus can express.
    [ObservableProperty] private bool _useExtendedCatalog = true;
    [ObservableProperty] private bool _combineTokens = true;
    // Personal hints the owner supplies (name, family, pets, places). Free text; split on
    // commas, whitespace and newlines. Tried first and mixed into the combinator.
    [ObservableProperty] private string _personalWords = "";

    // --- mask options ---
    [ObservableProperty] private bool _charLower = true;
    [ObservableProperty] private bool _charUpper;
    [ObservableProperty] private bool _charDigits;
    [ObservableProperty] private bool _charSymbols;
    [ObservableProperty] private string _customChars = "";
    [ObservableProperty] private int _minLength = 1;
    [ObservableProperty] private int _maxLength = 4;

    // --- hybrid options (word + brute-forced affix) ---
    // Base words come from the same Dictionary options above (personal words, built-in, wordlist…).
    [ObservableProperty] private bool _affixDigits = true;
    [ObservableProperty] private bool _affixSymbols;
    [ObservableProperty] private bool _affixLower;
    [ObservableProperty] private bool _affixUpper;
    [ObservableProperty] private string _affixExtra = "";
    [ObservableProperty] private int _affixMin;
    [ObservableProperty] private int _affixMax = 4;
    [ObservableProperty] private bool _affixAsSuffix = true; // false => prefix

    partial void OnAffixDigitsChanged(bool value) => RecomputeEstimate();
    partial void OnAffixSymbolsChanged(bool value) => RecomputeEstimate();
    partial void OnAffixLowerChanged(bool value) => RecomputeEstimate();
    partial void OnAffixUpperChanged(bool value) => RecomputeEstimate();
    partial void OnAffixMinChanged(int value) => RecomputeEstimate();
    partial void OnAffixMaxChanged(int value) => RecomputeEstimate();

    /// <summary>Named hybrid presets for common human patterns ("word + year", etc.).</summary>
    public IReadOnlyList<string> HybridTemplates { get; } =
    [
        "Word + digits (0–4)",
        "Word + 4-digit year",
        "Word + 1–2 symbols",
        "Word + digits & symbol (0–3)",
        "Symbols/digits + Word (prefix 0–2)",
    ];
    [ObservableProperty] private string? _selectedHybridTemplate;
    partial void OnSelectedHybridTemplateChanged(string? value)
    {
        switch (value)
        {
            case "Word + digits (0–4)":
                SetAffix(d: true, s: false, lo: false, up: false, min: 0, max: 4, suffix: true); break;
            case "Word + 4-digit year":
                SetAffix(d: true, s: false, lo: false, up: false, min: 4, max: 4, suffix: true); break;
            case "Word + 1–2 symbols":
                SetAffix(d: false, s: true, lo: false, up: false, min: 1, max: 2, suffix: true); break;
            case "Word + digits & symbol (0–3)":
                SetAffix(d: true, s: true, lo: false, up: false, min: 0, max: 3, suffix: true); break;
            case "Symbols/digits + Word (prefix 0–2)":
                SetAffix(d: true, s: true, lo: false, up: false, min: 0, max: 2, suffix: false); break;
        }
    }

    private void SetAffix(bool d, bool s, bool lo, bool up, int min, int max, bool suffix)
    {
        AffixDigits = d; AffixSymbols = s; AffixLower = lo; AffixUpper = up;
        AffixMin = min; AffixMax = max; AffixAsSuffix = suffix;
    }

    [ObservableProperty] private int _threads = Environment.ProcessorCount;

    // --- pre-start estimate ("how long would this take?") ---
    [ObservableProperty] private string _estimateText = "—";
    [ObservableProperty][NotifyCanExecuteChangedFor(nameof(BenchmarkCommand))] private bool _isBenchmarking;
    private double? _measuredRate; // measured candidates/sec for the selected archive, if benchmarked

    private bool CanBenchmark => ArchivePath is not null && !IsRunning && !IsBenchmarking;

    [RelayCommand(CanExecute = nameof(CanBenchmark))]
    private async Task BenchmarkAsync()
    {
        if (ArchivePath is null) return;
        try
        {
            IsBenchmarking = true;
            var prior = EstimateText;
            EstimateText = "Benchmarking verification speed on this archive…";
            var verifier = _verifiers.Create(ArchivePath);
            var result = await VerifyBenchmark.RunAsync(verifier, Math.Max(1, Threads), durationMs: 2500);
            _measuredRate = result.CandidatesPerSecond > 0 ? result.CandidatesPerSecond : null;
            RecomputeEstimate();
            if (_measuredRate is null) EstimateText = prior;
        }
        catch (Exception ex)
        {
            _dialogs.ShowError("Benchmark", ex.Message);
        }
        finally { IsBenchmarking = false; }
    }

    partial void OnCharLowerChanged(bool value) => RecomputeEstimate();
    partial void OnCharUpperChanged(bool value) => RecomputeEstimate();
    partial void OnCharDigitsChanged(bool value) => RecomputeEstimate();
    partial void OnCharSymbolsChanged(bool value) => RecomputeEstimate();
    partial void OnCustomCharsChanged(string value) => RecomputeEstimate();
    partial void OnMinLengthChanged(int value) => RecomputeEstimate();
    partial void OnMaxLengthChanged(int value) => RecomputeEstimate();
    partial void OnThreadsChanged(int value) => RecomputeEstimate();

    private void RecomputeEstimate()
    {
        if (AttackIsDictionary)
        {
            EstimateText = "Dictionary + libraries: a common or hint-derived password is found in "
                         + "seconds to minutes; otherwise it runs until the lists are exhausted.";
            return;
        }

        if (AttackIsHybrid)
        {
            var alpha = AffixAlphabetSize();
            if (alpha == 0 && AffixMax > 0) { EstimateText = "Choose at least one affix character class."; return; }
            long perWord = 0;
            for (var len = Math.Max(0, AffixMin); len <= Math.Max(0, AffixMax); len++)
                perWord += (long)Math.Min(1e15, Math.Pow(Math.Max(1, alpha), len));
            var pos = AffixAsSuffix ? "after" : "before";
            EstimateText =
                $"Hybrid: each base word × ~{perWord:N0} affix(es) placed {pos} the word. " +
                "Fast with a short personal list; the built-in list or catalog multiplies this out — keep the affix short.";
            return;
        }

        var charset = CharsetFlags.None;
        if (CharLower) charset |= CharsetFlags.Lowercase;
        if (CharUpper) charset |= CharsetFlags.Uppercase;
        if (CharDigits) charset |= CharsetFlags.Digits;
        if (CharSymbols) charset |= CharsetFlags.Symbols;

        if (charset == CharsetFlags.None && string.IsNullOrEmpty(CustomChars))
        {
            EstimateText = "Enable at least one character class.";
            return;
        }
        if (MinLength < 1 || MaxLength < MinLength)
        {
            EstimateText = "Set a valid length range (min ≥ 1, max ≥ min).";
            return;
        }

        var mask = new MaskAttackConfig(charset, CustomChars, MinLength, MaxLength);
        var est = _measuredRate is { } rate
            ? CrackTimeEstimator.ForKeyspace(CrackTimeEstimator.MaskKeyspace(mask), rate)
            : CrackTimeEstimator.ForMask(mask, Math.Max(1, Threads));
        var verdict = est.Feasibility == CrackFeasibility.Infeasible
            ? "⚠ Infeasible — "
            : $"{est.Feasibility}: ";
        var basis = _measuredRate is null ? " (estimated rate — click Benchmark for your real speed)" : " (measured on this archive)";
        EstimateText = verdict + est.Summary + basis;
    }

    // --- live state ---
    [ObservableProperty][NotifyCanExecuteChangedFor(nameof(StartCommand))]
    [NotifyCanExecuteChangedFor(nameof(PauseResumeCommand))][NotifyCanExecuteChangedFor(nameof(StopCommand))]
    [NotifyCanExecuteChangedFor(nameof(BenchmarkCommand))]
    private bool _isRunning;
    [ObservableProperty] private bool _isPaused;
    [ObservableProperty] private string _status = "Acknowledge the notice, pick an archive, and configure an attack.";
    [ObservableProperty] private string _triedText = "0";
    [ObservableProperty] private string _keyspaceText = "—";
    [ObservableProperty] private string _speedText = "—";
    [ObservableProperty] private string _elapsedText = "00:00:00";
    [ObservableProperty] private string _etaText = "—";
    [ObservableProperty] private string _lastCandidate = "";
    [ObservableProperty] private double _percent;
    [ObservableProperty] private bool _isIndeterminate = true;
    [ObservableProperty] private string? _foundPassword;

    [RelayCommand]
    private void BrowseArchive()
    {
        var path = _files.OpenFile("Select encrypted archive", "Archives|*.zip;*.7z;*.rar|All files|*.*");
        if (path is not null) { ArchivePath = path; _resumeFrom = null; }
    }

    [RelayCommand]
    private void BrowseWordlist()
    {
        var path = _files.OpenFile("Select wordlist", "Text files|*.txt;*.lst;*.dic|All files|*.*");
        if (path is not null) WordlistPath = path;
    }

    private bool CanStart => AuthorizationAcknowledged && ArchivePath is not null && !IsRunning;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        AttackConfig config;
        try { config = BuildConfig(); }
        catch (Exception ex) { _dialogs.ShowError("Attack configuration", ex.Message); return; }

        _engine = new RecoveryEngine(_generators, _verifiers);
        _pause = new PauseControl();
        _cts = new CancellationTokenSource();
        FoundPassword = null;
        IsRunning = true;
        IsPaused = false;
        Status = "Running…";

        var progress = new Progress<RecoveryProgress>(UpdateProgress);
        var archive = ArchivePath!;
        try
        {
            var result = await _engine.RunAsync(archive, config, progress, _pause, _resumeFrom, _cts.Token);
            OnFinished(result);
        }
        catch (Exception ex)
        {
            Status = $"Error: {ex.Message}";
        }
        finally
        {
            IsRunning = false;
            IsPaused = false;
        }
    }

    private bool CanPauseResumeOrStop => IsRunning;

    [RelayCommand(CanExecute = nameof(CanPauseResumeOrStop))]
    private void PauseResume()
    {
        if (_pause is null) return;
        if (_pause.IsPaused) { _pause.Resume(); IsPaused = false; Status = "Running…"; }
        else { _pause.Pause(); IsPaused = true; Status = "Paused."; }
    }

    [RelayCommand(CanExecute = nameof(CanPauseResumeOrStop))]
    private void Stop() => _cts?.Cancel();

    [RelayCommand]
    private async Task SaveSessionAsync()
    {
        if (_engine is null) { _dialogs.ShowError("Save session", "There is no run to save."); return; }
        var path = _files.SaveFile("Save recovery session", "Zipify session|*.zipify-session", "recovery.zipify-session");
        if (path is null) return;
        await _sessions.SaveAsync(_engine.Snapshot(), path);
        Status = "Session saved. You can resume it later.";
    }

    [RelayCommand]
    private async Task LoadSessionAsync()
    {
        var path = _files.OpenFile("Load recovery session", "Zipify session|*.zipify-session|All files|*.*");
        if (path is null) return;
        _resumeFrom = await _sessions.LoadAsync(path);
        ArchivePath = _resumeFrom.ArchivePath;
        Status = $"Loaded session — {_resumeFrom.Tried:N0} candidates already tried. Press Start to resume.";
    }

    private AttackConfig BuildConfig()
    {
        var threads = Math.Max(1, Threads);

        if (AttackIsDictionary)
            return new AttackConfig(AttackKind.Dictionary, BuildDictionaryConfig(), null, threads);

        if (AttackIsHybrid)
        {
            var affixCharset = AffixCharset();
            if (affixCharset == CharsetFlags.None && string.IsNullOrEmpty(AffixExtra) && AffixMax > 0)
                throw new InvalidOperationException("Choose at least one affix character class (or set the max length to 0).");

            var hybrid = new HybridAttackConfig(
                BuildDictionaryConfig(), affixCharset, AffixExtra, Math.Max(0, AffixMin), Math.Max(0, AffixMax),
                AffixAsSuffix ? AffixPosition.Suffix : AffixPosition.Prefix);
            return new AttackConfig(AttackKind.Hybrid, null, null, threads, hybrid);
        }

        var charset = CharsetFlags.None;
        if (CharLower) charset |= CharsetFlags.Lowercase;
        if (CharUpper) charset |= CharsetFlags.Uppercase;
        if (CharDigits) charset |= CharsetFlags.Digits;
        if (CharSymbols) charset |= CharsetFlags.Symbols;

        var mask = new MaskAttackConfig(charset, CustomChars, MinLength, MaxLength);
        return new AttackConfig(AttackKind.Mask, null, mask, threads);
    }

    /// <summary>Builds the dictionary config from the shared Dictionary options (used by both the
    /// Dictionary attack and as the base-word source for a Hybrid attack).</summary>
    private DictionaryAttackConfig BuildDictionaryConfig()
    {
        var rules = WordRules.None;
        if (RuleAppendDigits) rules |= WordRules.AppendDigits;
        if (RuleAppendNumbers) rules |= WordRules.AppendCommonNumbers;
        if (RuleCapitalize) rules |= WordRules.Capitalize;
        if (RuleLeetspeak) rules |= WordRules.Leetspeak;
        if (RuleReverse) rules |= WordRules.ReverseWord;
        if (RuleAppendSymbols) rules |= WordRules.AppendSymbols;

        var personal = (PersonalWords ?? "")
            .Split([',', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new DictionaryAttackConfig(
            WordlistPath, IncludeBuiltInList, rules, UseExtendedCatalog, CombineTokens,
            personal.Count > 0 ? personal : null);
    }

    private CharsetFlags AffixCharset()
    {
        var c = CharsetFlags.None;
        if (AffixLower) c |= CharsetFlags.Lowercase;
        if (AffixUpper) c |= CharsetFlags.Uppercase;
        if (AffixDigits) c |= CharsetFlags.Digits;
        if (AffixSymbols) c |= CharsetFlags.Symbols;
        return c;
    }

    /// <summary>Approximate affix alphabet size for the estimate (matches the mask alphabet classes).</summary>
    private int AffixAlphabetSize()
    {
        var n = 0;
        if (AffixLower) n += 26;
        if (AffixUpper) n += 26;
        if (AffixDigits) n += 10;
        if (AffixSymbols) n += 33; // the mask symbol set
        n += (AffixExtra ?? "").Distinct().Count();
        return n;
    }

    private void UpdateProgress(RecoveryProgress p)
    {
        TriedText = p.Tried.ToString("N0");
        KeyspaceText = p.Keyspace?.ToString("N0") ?? "unbounded";
        SpeedText = $"{p.CandidatesPerSecond:N0}/s";
        ElapsedText = p.Elapsed.ToString(@"hh\:mm\:ss");
        EtaText = p.EstimatedRemaining is { } eta ? eta.ToString(@"hh\:mm\:ss") : "—";
        LastCandidate = p.LastCandidate ?? "";
        if (p.Fraction is { } f) { IsIndeterminate = false; Percent = f * 100.0; }
        else IsIndeterminate = true;
    }

    private void OnFinished(RecoveryResult result)
    {
        Status = result.Message;
        if (result.Outcome == RecoveryOutcome.Found)
        {
            FoundPassword = result.Password;
            _dialogs.ShowInfo("Password found", $"The password is:\n\n{result.Password}");
        }
    }
}
