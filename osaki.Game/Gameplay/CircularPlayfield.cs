using osaki.Game.Configuration;
using osaki.Game.Core;
using osaki.Game.UI;
using osu.Framework.Allocation;
using osu.Framework.Audio.Track;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input;
using osuTK;
using osuTK.Input;

namespace osaki.Game.Gameplay;

/// <summary>
/// The circular playfield: judgement ring at the centre of the viewport, notes travelling
/// outward toward it, a paddle riding the circumference, and the music-reactive
/// visualization outside the ring. Scales proportionally with the viewport.
///
/// Input: absolute mouse angle relative to the playfield centre, or keyboard rotation
/// (Left/Right or A/D) integrated frame-rate-independently. Angular wrapping at 0/360
/// is handled by <see cref="Angular"/>.
/// </summary>
public partial class CircularPlayfield : CompositeDrawable
{
    private readonly OsakiChart chart;
    private readonly DifficultyPreset preset;

    private readonly CircularProgress ringBackground;
    private readonly CircularProgress ringGlow;
    private readonly SpectrumRing spectrum;
    private readonly RippleLayer ripples;
    private readonly Container noteLayer;
    private readonly Paddle paddle;
    private readonly ParticleLayer particles;
    private readonly OsakiSpriteText comboText;
    private readonly OsakiSpriteText judgementText;

    private readonly List<(OsakiEvent Event, bool IsChain)> spawnList;
    private readonly Dictionary<OsakiEvent, NoteDrawable> activeNotes = new Dictionary<OsakiEvent, NoteDrawable>();
    private int spawnIndex;

    private float ringRadius = 100;
    private bool reducedEffects;
    private bool reducedFlashing;
    private double glowUntil;

    /// <summary>Current paddle centre angle in degrees.</summary>
    public float PaddleAngle => paddle.Angle;

    public bool VisualizerMode { get; }

    /// <summary>When enabled, the paddle automatically tracks upcoming notes (demo/testing harness).</summary>
    public bool Autopilot { get; set; }

    [Resolved]
    private OsakiConfigManager config { get; set; } = null!;

    public CircularPlayfield(OsakiChart chart, DifficultyPreset preset, bool visualizerMode)
    {
        this.chart = chart;
        this.preset = preset;
        VisualizerMode = visualizerMode;

        Anchor = Anchor.Centre;
        Origin = Anchor.Centre;

        spawnList = flatten(chart);

        ringBackground = ArcHelper.Ring(100, 2, OsakiColours.Ring);
        AddInternal(ringBackground);

        ringGlow = ArcHelper.Ring(100, 3, OsakiColours.Accent);
        ringGlow.Alpha = 0;
        AddInternal(ringGlow);

        spectrum = new SpectrumRing();
        AddInternal(spectrum);

        ripples = new RippleLayer();
        ripples.OnBeat += on_beat;
        AddInternal(ripples);

        noteLayer = new Container { RelativeSizeAxes = Axes.Both };
        AddInternal(noteLayer);

        paddle = new Paddle(preset.PaddleHalfWidth);
        AddInternal(paddle);

        particles = new ParticleLayer();
        AddInternal(particles);

        comboText = new OsakiSpriteText(56, OsakiColours.Text, centred: true) { Text = string.Empty, Alpha = 0.9f };
        AddInternal(comboText);

        judgementText = new OsakiSpriteText(20, OsakiColours.TextDim, centred: true)
        {
            Text = string.Empty,
            Position = new Vector2(0, 52)
        };
        AddInternal(judgementText);
    }

    private static List<(OsakiEvent, bool)> flatten(OsakiChart chart)
    {
        var list = new List<(OsakiEvent, bool)>();
        foreach (var e in chart.Events.OrderBy(e => e.Time))
        {
            list.Add((e, false));
            if (e.Chain != null)
                foreach (var c in e.Chain.OrderBy(c => c.Time))
                    list.Add((c, true));
        }

        return list;
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();

        reducedEffects = config.Get<bool>(OsakiSetting.ReducedEffects);
        reducedFlashing = config.Get<bool>(OsakiSetting.ReducedFlashing);

        spectrum.SetReducedEffects(reducedEffects);
        ripples.SetReducedEffects(reducedEffects);
        ripples.SetReducedFlashing(reducedFlashing);
        particles.SetReducedEffects(reducedEffects);
        paddle.SetReducedEffects(reducedEffects);

        config.GetBindable<bool>(OsakiSetting.ReducedEffects).ValueChanged += e =>
        {
            reducedEffects = e.NewValue;
            spectrum.SetReducedEffects(reducedEffects);
            ripples.SetReducedEffects(reducedEffects);
            particles.SetReducedEffects(reducedEffects);
            paddle.SetReducedEffects(reducedEffects);
        };

        config.GetBindable<bool>(OsakiSetting.ReducedFlashing).ValueChanged += e =>
        {
            reducedFlashing = e.NewValue;
            ripples.SetReducedFlashing(reducedFlashing);
        };
    }

    public void SetTrack(Track? track)
    {
        spectrum.SetTrack(track);
        ripples.SetTrack(track);
    }

    protected override void Update()
    {
        base.Update();

        double gameTime = Time.Current;
        float side = Math.Min(DrawWidth, DrawHeight);
        ringRadius = side * 0.36f;

        layout_ring();

        if (Autopilot)
            update_autopilot(gameTime);
        else if (!VisualizerMode)
            update_input();

        update_notes(gameTime);

        paddle.UpdateGeometry(gameTime, ringRadius);
        paddle.Alpha = VisualizerMode ? 0 : 1;
        spectrum.UpdateGeometry(gameTime, ringRadius * 1.16f);
        ripples.UpdateGeometry(gameTime, ringRadius, chart.BeatTimes);
        particles.UpdateGeometry(gameTime, (float)Time.Elapsed);

        if (glowUntil > 0 && gameTime > glowUntil)
        {
            ringGlow.Alpha = 0;
            glowUntil = 0;
        }
    }

    private void layout_ring()
    {
        float outer = ringRadius + 1;
        ringBackground.Size = new Vector2(outer * 2);
        ringBackground.InnerRadius = Math.Clamp(2f / outer, 0.001f, 1f);

        float glowOuter = ringRadius + 1.5f;
        ringGlow.Size = new Vector2(glowOuter * 2);
        ringGlow.InnerRadius = Math.Clamp(3f / glowOuter, 0.001f, 1f);
    }

    private void update_input()
    {
        var input = GetContainingInputManager();
        var keys = input.CurrentState.Keyboard.Keys;
        float dt = (float)Time.Elapsed / 1000f;
        float speed = (float)config.Get<double>(OsakiSetting.KeyboardSpeed);

        bool keyboardActive = false;

        if (keys.Contains(Key.Left) || keys.Contains(Key.A))
        {
            paddle.Angle -= speed * dt;
            keyboardActive = true;
        }

        if (keys.Contains(Key.Right) || keys.Contains(Key.D))
        {
            paddle.Angle += speed * dt;
            keyboardActive = true;
        }

        if (keyboardActive)
        {
            paddle.Angle = Angular.Wrap360(paddle.Angle);
            return;
        }

        // Absolute mouse angle relative to the playfield centre.
        Vector2 localMouse = ToLocalSpace(input.CurrentState.Mouse.Position) - DrawSize / 2f;
        float distance = localMouse.Length;

        if (distance > ringRadius * 0.2f && distance < ringRadius * 1.6f)
            paddle.Angle = Angular.FromVector(localMouse);
    }

    private void update_autopilot(double gameTime)
    {
        // Perfect-play harness: track the angle of the next judgeable event.
        foreach (var (ev, _) in spawnList)
        {
            double judgeTime = ev.Type is NoteType.Ribbon or NoteType.Spin ? ev.Time + ev.Duration * 0.5 : ev.Time;
            if (judgeTime >= gameTime - 50)
            {
                paddle.Angle = ev.Angle;
                return;
            }
        }
    }

    private void update_notes(double gameTime)
    {
        float approach = preset.ApproachDuration;

        while (spawnIndex < spawnList.Count && spawnList[spawnIndex].Event.Time - approach <= gameTime)
        {
            var (ev, isChain) = spawnList[spawnIndex++];
            var note = new NoteDrawable(ev, approach, isChain);
            activeNotes[ev] = note;
            noteLayer.Add(note);
        }

        foreach (var pair in activeNotes.ToArray())
        {
            var note = pair.Value;
            note.UpdateGeometry(gameTime, ringRadius, approach);

            if (note.Expired(gameTime))
            {
                activeNotes.Remove(pair.Key);
                note.RemoveAndDisposeImmediately();
            }
        }
    }

    /// <summary>Visual feedback for a judgement, driven by the player screen's judgement engine.</summary>
    public void ApplyJudgement(JudgedEvent judged, int combo)
    {
        double gameTime = Time.Current;

        if (activeNotes.TryGetValue(judged.Event, out var note))
            note.ApplyJudgement(judged);

        var colour = judged.Judgement switch
        {
            Judgement.Perfect => OsakiColours.Perfect,
            Judgement.Good => OsakiColours.Good,
            _ => OsakiColours.Miss
        };

        judgementText.Text = judged.Judgement.ToString().ToUpperInvariant();
        judgementText.FadeColour(colour, 60);
        judgementText.FadeIn(60).Then().FadeOut(400);

        if (judged.Judgement != Judgement.Miss)
        {
            Vector2 offset = Angular.ToVector(judged.Event.Angle, ringRadius);
            particles.SpawnHit(offset, colour, gameTime, count: judged.Event.Type == NoteType.Burst ? 16 : 8);

            if (judged.Event.Type == NoteType.Burst)
                particles.SpawnShockwave(ringRadius * 0.9f, OsakiColours.Burst, gameTime, growth: 0.25f);

            if (judged.IsChainElement)
                particles.SpawnHit(offset, OsakiColours.Echo, gameTime, count: 5, speed: 90f);
        }

        if (combo > 0 && combo % 50 == 0)
        {
            particles.SpawnShockwave(ringRadius, OsakiColours.Accent, gameTime, growth: 0.18f, lifetime: 500);
            flash_ring(0.5f);
        }

        comboText.Text = combo > 1 ? combo.ToString() : string.Empty;
        comboText.FadeIn(80);
    }

    public void SetCombo(int combo)
    {
        comboText.Text = combo > 1 ? combo.ToString() : string.Empty;
    }

    public void ClearCentreHud()
    {
        comboText.Text = string.Empty;
        judgementText.Text = string.Empty;
    }

    private void on_beat()
    {
        if (!reducedFlashing)
            flash_ring(0.28f);
    }

    private void flash_ring(float alpha)
    {
        ringGlow.Alpha = alpha;
        glowUntil = Time.Current + 90;
    }
}
