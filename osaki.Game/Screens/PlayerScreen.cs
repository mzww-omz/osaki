using osaki.Game.Configuration;
using osaki.Game.Core;
using osaki.Game.Core.Import;
using osaki.Game.Diagnostics;
using osaki.Game.Gameplay;
using osaki.Game.UI;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Track;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Timing;
using osuTK;
using osuTK.Input;

namespace osaki.Game.Screens;

/// <summary>
/// The gameplay screen. The audio playback clock is the authoritative timeline:
/// every frame the track's position drives the playfield clock and the judgement engine,
/// so judgement is deterministic and independent of frame rate.
///
/// F3 toggles the diagnostic overlay; F4 exports a diagnostic report.
/// </summary>
public partial class PlayerScreen : OsakiScreen
{
    private readonly ImportedBeatmap beatmap;
    private readonly DifficultyPreset preset;
    private readonly bool visualizerMode;

    [Resolved]
    private OsakiBeatmapLibrary library { get; set; } = null!;

    [Resolved]
    private OsakiConfigManager config { get; set; } = null!;

    [Resolved]
    private OsakiSession session { get; set; } = null!;

    [Resolved]
    private AudioManager audio { get; set; } = null!;

    [Resolved]
    private GameHost host { get; set; } = null!;

    [Resolved]
    private Storage storage { get; set; } = null!;

    private OsakiChart chart = null!;
    private Track track = null!;
    private readonly ManualClock manualClock = new ManualClock();

    private CircularPlayfield playfield = null!;
    private HudOverlay hud = null!;
    private Container pauseOverlay = null!;
    private DiagnosticOverlay diagnostics = null!;
    private OsakiSpriteText pauseStatusText = null!;

    private JudgementEngine engine = null!;
    private ScoreProcessor score = new ScoreProcessor();
    private readonly DiagnosticSession diagnosticSession = new DiagnosticSession();
    private int processedResults;
    private bool paused;
    private bool finished;
    private bool settling;
    private bool escapeHeld;
    private bool f3Held;
    private bool f4Held;
    private JudgedEvent? lastJudged;
    private string lastReportPath = string.Empty;

    /// <summary>Perfect-play harness used by the automated demo/screenshot run.</summary>
    public bool Autopilot { get; set; }

    /// <summary>Start with the diagnostic overlay visible (screenshot harness).</summary>
    public bool ShowDiagnostics { get; set; }

    /// <summary>Harness accessors for the automated verification runs.</summary>
    public bool IsSettling => settling;
    public bool IsFinished => finished;

    /// <summary>Build the diagnostic report text for the current session.</summary>
    public string BuildDiagnosticReport() => diagnosticSession.BuildReport(config, chart, preset);

    /// <summary>Export the diagnostic report and return the file path.</summary>
    public string ExportDiagnostics()
    {
        lastReportPath = diagnosticSession.Export(storage, config, chart, preset,
            visualizerMode ? "visualizer mode — no judgements recorded" : string.Empty);
        return lastReportPath;
    }

    /// <summary>Diagnostic snapshot for the automated demo run.</summary>
    public string DiagnosticInfo =>
        $"{track.GetType().Name} time={track.CurrentTime:F0} len={track.Length:F0} chartEnd={chart.EndTime:F0} finished={finished} paused={paused} results={engine.Results.Count} score={score.Score}";

    public PlayerScreen(ImportedBeatmap beatmap, DifficultyPreset preset, bool visualizerMode = false)
    {
        this.beatmap = beatmap;
        this.preset = preset;
        this.visualizerMode = visualizerMode;
    }

    [BackgroundDependencyLoader]
    private void load()
    {
        chart = library.GetChart(beatmap, preset);
        engine = new JudgementEngine(chart, preset);

        load_track();

        playfield = new CircularPlayfield(chart, preset, visualizerMode)
        {
            Clock = new FramedClock(manualClock),
            Autopilot = Autopilot
        };
        playfield.SetTrack(track);
        AddInternal(playfield);

        hud = new HudOverlay(chart, visualizerMode);
        AddInternal(hud);

        diagnostics = new DiagnosticOverlay();
        AddInternal(diagnostics);

        build_pause_overlay();

        track.Completed += on_track_completed;
    }

    private void load_track()
    {
        if (!string.IsNullOrEmpty(beatmap.AudioPath))
        {
            try
            {
                var store = new StorageBackedResourceStore(library.GetBeatmapStorage(beatmap));
                track = audio.GetTrackStore(store).Get(beatmap.Data.AudioFilename);
            }
            catch
            {
                track = null!;
            }
        }

        // Silent charts (or unreadable audio) run on a virtual track of the chart's length.
        track ??= audio.Tracks.GetVirtual(Math.Max(chart.EndTime + 3000, 5000), beatmap.Data.Title);
        track.Volume.BindTo(config.GetBindable<double>(OsakiSetting.TrackVolume));
    }

    public override void OnEntering(ScreenTransitionEvent e)
    {
        base.OnEntering(e);
        Scheduler.AddDelayed(() =>
        {
            track.Seek(0);
            track.Start();
        }, 150);

        if (ShowDiagnostics)
            diagnostics.SetVisible(true);
    }

    public override bool OnExiting(ScreenExitEvent e)
    {
        track.Stop();
        return base.OnExiting(e);
    }

    protected override void Update()
    {
        base.Update();

        if (finished)
            return;

        var keys = GetContainingInputManager().CurrentState.Keyboard.Keys;

        bool escapeDown = keys.Contains(Key.Escape);
        if (escapeDown && !escapeHeld)
            toggle_pause();
        escapeHeld = escapeDown;

        bool f3Down = keys.Contains(Key.F3);
        if (f3Down && !f3Held)
            diagnostics.Toggle();
        f3Held = f3Down;

        bool f4Down = keys.Contains(Key.F4);
        if (f4Down && !f4Held)
            export_diagnostic_report();
        f4Held = f4Down;

        if (paused)
            return;

        double audioTime = track.CurrentTime;
        manualClock.CurrentTime = audioTime;

        // The playfield scales proportionally with the viewport.
        float side = Math.Min(DrawWidth, DrawHeight) * 0.92f;
        playfield.Size = new Vector2(side);

        if (!visualizerMode && !settling)
        {
            engine.ProcessSample(audioTime, playfield.PaddleAngle);

            while (processedResults < engine.Results.Count)
            {
                var judged = engine.Results[processedResults++];
                score.Apply(judged);
                diagnosticSession.SampleJudgement(judged, score.Combo);
                lastJudged = judged;
                playfield.ApplyJudgement(judged, score.Combo);
            }
        }

        double totalTime = Math.Max(track.Length, chart.EndTime);
        hud.UpdateValues(score.Score, score.Accuracy, audioTime, totalTime, visualizerMode);

        // Diagnostics: frame pacing, thread performance and clock synchronization.
        double clockDeviation = playfield.Time.Current - audioTime;
        diagnosticSession.SampleFrame(Time.Elapsed, clockDeviation);
        if (diagnostics.Visible)
            update_diagnostic_text(audioTime, clockDeviation);

        if (!settling && audioTime > chart.EndTime + 2500)
            begin_finish();
    }

    private void update_diagnostic_text(double audioTime, double clockDeviation)
    {
        var next = playfield.NextEventInfo(audioTime);
        var updateClock = host.UpdateThread.Clock;
        var drawClock = host.DrawThread.Clock;

        diagnostics.SetText(
            $"fps (update)   {updateClock.FramesPerSecond:F0}  jitter {updateClock.Jitter:F1} ms\n" +
            $"fps (draw)     {drawClock.FramesPerSecond:F0}  jitter {drawClock.Jitter:F1} ms\n" +
            $"frame time     {Time.Elapsed:F1} ms\n" +
            $"audio pos      {audioTime:F0} ms\n" +
            $"gameplay clock {playfield.Time.Current:F0} ms\n" +
            $"clock deviation {clockDeviation:+F1;-F1;0.0} ms\n" +
            $"paddle angle   {playfield.PaddleAngle:F1} deg\n" +
            $"target angle   {(next.HasValue ? next.Value.Angle.ToString("F1") + " deg" : "-")}\n" +
            $"angular error  {(lastJudged != null ? lastJudged.AngularError.ToString("F1") + " deg" : "-")} ({lastJudged?.Judgement.ToString() ?? "-"})\n" +
            $"note type      {(next.HasValue ? next.Value.Type.ToString() : "-")}\n" +
            $"notes active   {playfield.ActiveNoteCount}\n" +
            $"particles      {playfield.ParticleCount}\n" +
            $"effects active {playfield.EffectCount}\n" +
            $"preset         {playfield.PresetName} / {config.Get<string>(OsakiSetting.VisualPreset)}\n" +
            $"F3 overlay  F4 report");
    }

    private void export_diagnostic_report()
    {
        try
        {
            lastReportPath = diagnosticSession.Export(storage, config, chart, preset,
                visualizerMode ? "visualizer mode — no judgements recorded" : string.Empty);
            pauseStatusText.Text = $"report: {Path.GetFileName(lastReportPath)}";
            diagnostics.SetText(diagnostics.Visible ? $"report exported:\n{lastReportPath}" : string.Empty);
        }
        catch (Exception e)
        {
            pauseStatusText.Text = $"report failed: {e.Message}";
        }
    }

    private void on_track_completed()
    {
        // The track ending is a fallback; the time-based check above is primary.
        Schedule(() =>
        {
            if (!finished && !settling && track.CurrentTime >= track.Length - 50)
                begin_finish();
        });
    }

    /// <summary>
    /// Gameplay-to-results transition: let remaining notes and particles settle,
    /// then hand over to the results screen.
    /// </summary>
    private void begin_finish()
    {
        if (finished || settling)
            return;

        settling = true;
        track.Stop();
        playfield.Settle();

        Scheduler.AddDelayed(complete_finish, 900);
    }

    private void complete_finish()
    {
        if (finished)
            return;

        finished = true;

        if (!visualizerMode)
        {
            engine.Flush();
            while (processedResults < engine.Results.Count)
            {
                var judged = engine.Results[processedResults++];
                score.Apply(judged);
                diagnosticSession.SampleJudgement(judged, score.Combo);
            }
        }

        if (visualizerMode)
        {
            // Visualizer mode never submits scores.
            ValidForResume = false;
            this.Exit();
            return;
        }

        var result = new PlayResult(
            score.Score,
            score.Accuracy,
            score.MaxCombo,
            score.CountPerfect,
            score.CountGood,
            score.CountMiss,
            score.FullCombo,
            score.Grade.ToString());

        bool isNewBest = session.Scores.Submit(beatmap.Id, preset.Name, chart.ConversionVersion, result);

        ValidForResume = false;
        this.Push(new ResultsScreen(beatmap, chart, preset, result, isNewBest,
            session.Scores.GetBest(beatmap.Id, preset.Name, chart.ConversionVersion)));
    }

    private void toggle_pause()
    {
        if (finished || settling)
            return;

        paused = !paused;

        if (paused)
        {
            track.Stop();
            pauseOverlay.Show();
        }
        else
        {
            pauseOverlay.Hide();
            track.Start();
        }
    }

    private void build_pause_overlay()
    {
        pauseStatusText = new OsakiSpriteText(14, OsakiColours.TextDim, centred: true)
        {
            Text = "F3 diagnostics · F4 export report",
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre
        };

        pauseOverlay = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Alpha = 0,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = OsakiColours.Background,
                    Alpha = 0.85f
                },
                new FillFlowContainer
                {
                    Direction = FillDirection.Vertical,
                    AutoSizeAxes = Axes.Both,
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Spacing = new Vector2(0, 14),
                    Children = new Drawable[]
                    {
                        new OsakiSpriteText(40, centred: true) { Text = "paused", Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre },
                        new OsakiButton("Resume", toggle_pause) { Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre },
                        new OsakiButton("Restart", () =>
                        {
                            session.RequestRetry(beatmap, preset, visualizerMode);
                            ValidForResume = false;
                            this.Exit();
                        }) { Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre },
                        new OsakiButton("Export diagnostic report", export_diagnostic_report) { Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre },
                        pauseStatusText,
                        new OsakiButton("Quit to song select", () =>
                        {
                            ValidForResume = false;
                            this.Exit();
                        }) { Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre }
                    }
                }
            }
        };

        AddInternal(pauseOverlay);
    }
}
