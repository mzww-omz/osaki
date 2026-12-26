using osaki.Game.Configuration;
using osaki.Game.Core;
using osaki.Game.Core.Import;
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
    private Storage storage { get; set; } = null!;

    private OsakiChart chart = null!;
    private Track track = null!;
    private readonly ManualClock manualClock = new ManualClock();

    private CircularPlayfield playfield = null!;
    private HudOverlay hud = null!;
    private Container pauseOverlay = null!;

    private JudgementEngine engine = null!;
    private ScoreProcessor score = new ScoreProcessor();
    private int processedResults;
    private bool paused;
    private bool finished;
    private bool escapeHeld;

    /// <summary>Perfect-play harness used by the automated demo/screenshot run.</summary>
    public bool Autopilot { get; set; }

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

        if (paused)
            return;

        double audioTime = track.CurrentTime;
        manualClock.CurrentTime = audioTime;

        // The playfield scales proportionally with the viewport.
        float side = Math.Min(DrawWidth, DrawHeight) * 0.92f;
        playfield.Size = new Vector2(side);

        if (!visualizerMode)
        {
            engine.ProcessSample(audioTime, playfield.PaddleAngle);

            while (processedResults < engine.Results.Count)
            {
                var judged = engine.Results[processedResults++];
                score.Apply(judged);
                playfield.ApplyJudgement(judged, score.Combo);
            }
        }

        double totalTime = Math.Max(track.Length, chart.EndTime);
        hud.UpdateValues(score.Score, score.Accuracy, audioTime, totalTime, visualizerMode);

        if (audioTime > chart.EndTime + 2500)
            finish();
    }

    private void on_track_completed()
    {
        // The track ending is a fallback; the time-based check above is primary.
        Schedule(() =>
        {
            if (!finished && track.CurrentTime >= track.Length - 50)
                finish();
        });
    }

    private void finish()
    {
        if (finished)
            return;

        finished = true;
        track.Stop();

        if (!visualizerMode)
        {
            engine.Flush();
            while (processedResults < engine.Results.Count)
            {
                var judged = engine.Results[processedResults++];
                score.Apply(judged);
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

        bool isNewBest = session.Scores.Submit(beatmap.Id, preset.Name, result);

        ValidForResume = false;
        this.Push(new ResultsScreen(beatmap, chart, preset, result, isNewBest, session.Scores.GetBest(beatmap.Id, preset.Name)));
    }

    private void toggle_pause()
    {
        if (finished)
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
