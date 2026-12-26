namespace osaki.Game.Core.Conversion;

/// <summary>
/// The unified beatmap conversion pipeline:
///   Beatmap Import → Source Ruleset Parser → Unified Musical Events
///   → Radial Pattern Generator → Movement Budget / Difficulty Processing → Playable osaki Chart.
///
/// Conversion is deterministic: the same input bytes always produce the same chart hash.
/// The pipeline version is stamped on every chart via <see cref="OsakiChart.ConversionVersion"/>.
/// </summary>
public static class ChartConverter
{
    /// <summary>Time window (ms) within which taps are considered simultaneous and merged into a Burst.</summary>
    private const double simultaneous_tolerance = 5.0;

    public static OsakiChart Convert(BeatmapData beatmap, DifficultyPreset preset)
    {
        List<UnifiedEvent> unified = ToUnifiedEvents(beatmap);
        List<OsakiEvent> generated = RadialPatternGenerator.Generate(beatmap.Ruleset, unified, beatmap);
        List<OsakiEvent> events = PatternRefiner.Refine(generated, preset);

        var chart = new OsakiChart
        {
            ConversionVersion = OsakiChart.CurrentConversionVersion,
            Title = beatmap.Title,
            Artist = beatmap.Artist,
            Creator = beatmap.Creator,
            DifficultyName = beatmap.Version,
            Ruleset = beatmap.Ruleset,
            AudioFileName = beatmap.AudioFilename,
            Events = events,
            BeatTimes = beatmap.TimingPoints.Where(t => !t.Inherited).Select(t => (t.Time, t.BeatLength)).ToList()
        };

        double firstEvent = events.Count > 0 ? events.Min(e => e.Time) : 0;
        chart.LeadIn = Math.Clamp(firstEvent, 0, 2000);

        return DifficultyProcessor.Apply(chart, preset);
    }

    /// <summary>Source ruleset parser: hit objects → unified musical events.</summary>
    public static List<UnifiedEvent> ToUnifiedEvents(BeatmapData beatmap)
    {
        return beatmap.Ruleset switch
        {
            SourceRuleset.Standard => standard_events(beatmap),
            SourceRuleset.Taiko => taiko_events(beatmap),
            SourceRuleset.Catch => catch_events(beatmap),
            SourceRuleset.Mania => mania_events(beatmap),
            _ => throw new ArgumentOutOfRangeException(nameof(beatmap))
        };
    }

    private const float playfield_cx = 256f;
    private const float playfield_cy = 192f;

    private static float spatial_angle(HitObjectData obj) =>
        Angular.FromVector(new osuTK.Vector2(obj.X - playfield_cx, obj.Y - playfield_cy));

    private static List<UnifiedEvent> standard_events(BeatmapData beatmap)
    {
        var events = new List<UnifiedEvent>();

        foreach (var obj in beatmap.HitObjects.OrderBy(o => o.Time))
        {
            float angle = spatial_angle(obj);

            if (obj.IsCircle)
            {
                events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Tap, 0, angle, angle, 1f, 0, 1));
            }
            else if (obj.IsSlider)
            {
                double duration = beatmap.SliderDuration(obj);
                var path = new SliderPath(obj);
                int repeats = obj.RepeatCount;

                if (repeats >= 2)
                {
                    // Slider with repeats: primary note plus a chain of echoes at each repeat boundary.
                    var chain = new List<(double, float)>();
                    for (int k = 1; k <= repeats; k++)
                    {
                        var pos = path.PositionAt(obj.PixelLength * k, repeats);
                        chain.Add((obj.Time + duration * k / repeats, Angular.FromVector(pos - new osuTK.Vector2(playfield_cx, playfield_cy))));
                    }

                    var endPos = path.PositionAt(obj.PixelLength * repeats, repeats);
                    events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Chain, duration, angle,
                        Angular.FromVector(endPos - new osuTK.Vector2(playfield_cx, playfield_cy)),
                        1f, 0, repeats, chain));
                }
                else
                {
                    var endPos = path.PositionAt(obj.PixelLength, 1);
                    events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Hold, duration, angle,
                        Angular.FromVector(endPos - new osuTK.Vector2(playfield_cx, playfield_cy)), 1f, 0, 1));
                }
            }
            else if (obj.IsSpinner)
            {
                double end = obj.EndTime ?? obj.Time + 1000;
                events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Spinner, Math.Max(0, end - obj.Time), angle, angle, 1f, 0, 1));
            }
        }

        return merge_simultaneous_taps(events, simultaneous_tolerance);
    }

    private static List<UnifiedEvent> taiko_events(BeatmapData beatmap)
    {
        var events = new List<UnifiedEvent>();

        foreach (var obj in beatmap.HitObjects.OrderBy(o => o.Time))
        {
            bool isDrumroll = (obj.Type & 8) != 0;
            bool isBig = obj.IsBigNote || (obj.HitSound & 4) != 0;
            bool isKat = (obj.Type & 2) != 0;

            if (isDrumroll)
            {
                double end = obj.EndTime ?? obj.Time + 1000;
                events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Roll, Math.Max(100, end - obj.Time), 0, 0, 1f, 0, 1));
            }
            else if (isBig)
            {
                // Accented hits become Burst notes. Column 0 = don anchor, 1 = kat anchor.
                events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Accent, 0, 0, 0, 1.5f, isKat ? 1 : 0, 1));
            }
            else
            {
                events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Tap, 0, 0, 0, 1f, isKat ? 1 : 0, 1));
            }
        }

        return merge_simultaneous_taps(events, simultaneous_tolerance);
    }

    private static List<UnifiedEvent> catch_events(BeatmapData beatmap)
    {
        var events = new List<UnifiedEvent>();

        foreach (var obj in beatmap.HitObjects.OrderBy(o => o.Time))
        {
            float angle = obj.X / 512f * 360f;

            if (obj.IsCircle)
            {
                events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Tap, 0, angle, angle, 1f, 0, 1));
            }
            else if (obj.IsSlider)
            {
                double duration = beatmap.SliderDuration(obj);
                var path = new SliderPath(obj);
                var endPos = path.PositionAt(obj.PixelLength, obj.RepeatCount);
                float endAngle = endPos.X / 512f * 360f;

                if (duration >= 1500)
                    events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Hold, duration, angle, endAngle, 1f, 0, 1));
                else
                    events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Roll, duration, angle, endAngle, 1f, 0, 1));
            }
            else if (obj.IsSpinner)
            {
                double end = obj.EndTime ?? obj.Time + 1000;
                events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Spinner, Math.Max(0, end - obj.Time), angle, angle, 1f, 0, 1));
            }
        }

        return merge_simultaneous_taps(events, simultaneous_tolerance);
    }

    private static List<UnifiedEvent> mania_events(BeatmapData beatmap)
    {
        var events = new List<UnifiedEvent>();
        int keys = Math.Clamp((int)Math.Round(beatmap.CircleSize), 1, 18);
        if (keys <= 0)
            keys = 4;

        double columnWidth = 512.0 / keys;

        foreach (var obj in beatmap.HitObjects.OrderBy(o => o.Time))
        {
            int column = Math.Clamp((int)(obj.X / columnWidth), 0, keys - 1);

            if (obj.IsHold)
            {
                double end = obj.EndTime ?? obj.Time;
                events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Hold, Math.Max(0, end - obj.Time), 0, 0, 1f, column, 1));
            }
            else if (obj.IsCircle)
            {
                events.Add(new UnifiedEvent(obj.Time, UnifiedKind.Tap, 0, 0, 0, 1f, column, 1));
            }
        }

        // Mania chords share exact timestamps; merge taps into Bursts (never arpeggiated).
        return merge_simultaneous_taps(events, 0.5, keys);
    }

    /// <summary>
    /// Merges groups of simultaneous Tap events into a single Accent (Burst) event.
    /// Simultaneous notes are never arpeggiated to make conversion easier.
    /// </summary>
    private static List<UnifiedEvent> merge_simultaneous_taps(List<UnifiedEvent> events, double tolerance, int keys = 0)
    {
        var sorted = events.OrderBy(e => e.Time).ToList();
        var result = new List<UnifiedEvent>();

        int i = 0;
        while (i < sorted.Count)
        {
            var current = sorted[i];

            if (current.Kind != UnifiedKind.Tap)
            {
                result.Add(current);
                i++;
                continue;
            }

            var group = new List<UnifiedEvent> { current };
            int j = i + 1;
            while (j < sorted.Count && sorted[j].Kind == UnifiedKind.Tap && sorted[j].Time - current.Time <= tolerance)
            {
                group.Add(sorted[j]);
                j++;
            }

            if (group.Count == 1)
            {
                result.Add(current);
            }
            else
            {
                float meanAngle;
                if (keys > 0)
                {
                    // Mania: mean of the column angles.
                    meanAngle = Angular.Mean(group.Select(g => column_angle(g.Column, keys)).ToList());
                }
                else
                {
                    meanAngle = Angular.Mean(group.Select(g => g.AngleHint).ToList());
                }

                result.Add(current with
                {
                    Kind = UnifiedKind.Accent,
                    AngleHint = meanAngle,
                    Strength = Math.Min(2f, 1f + 0.5f * (group.Count - 1))
                });
            }

            i = j;
        }

        return result;
    }

    public static float column_angle(int column, int keys) =>
        Angular.Wrap360(-90f + (column + 0.5f) * 360f / keys);

    /// <summary>
    /// Assigns final radial angles, note types, chains and stream groupings to unified events.
    /// </summary>
    public static class RadialPatternGenerator
    {
        private const double taiko_stream_interval = 100.0;
        private const double catch_stream_interval = 130.0;

        public static List<OsakiEvent> Generate(SourceRuleset ruleset, List<UnifiedEvent> unified, BeatmapData beatmap)
        {
            var events = new List<OsakiEvent>();
            int groupId = 0;
            float lastAngle = 0;

            int keys = ruleset == SourceRuleset.Mania ? Math.Clamp((int)Math.Round(beatmap.CircleSize), 1, 18) : 0;
            if (ruleset == SourceRuleset.Mania && keys <= 0)
                keys = 4;

            // Taiko phrase state: a slowly rotating phrase centre keeps movement small
            // and musical. Don sits slightly counter-clockwise of the centre, kat slightly
            // clockwise; the centre advances one step every phrase (8 taps).
            float taikoCentre = 90f;
            int taikoTapIndex = 0;

            foreach (var u in unified.OrderBy(e => e.Time))
            {
                switch (u.Kind)
                {
                    case UnifiedKind.Tap:
                    {
                        float angle;
                        if (ruleset == SourceRuleset.Taiko)
                        {
                            taikoTapIndex++;
                            if (taikoTapIndex > 1 && taikoTapIndex % 8 == 1)
                                taikoCentre = Angular.Wrap360(taikoCentre + 45f);

                            angle = Angular.Wrap360(taikoCentre + (u.Column == 1 ? 25f : -25f));
                        }
                        else
                        {
                            angle = ruleset == SourceRuleset.Mania ? column_angle(u.Column, keys) : u.AngleHint;
                        }

                        events.Add(new OsakiEvent { Time = u.Time, Angle = angle, Type = NoteType.Pulse, Strength = u.Strength });
                        lastAngle = angle;
                        break;
                    }

                    case UnifiedKind.Accent:
                    {
                        float angle = ruleset == SourceRuleset.Taiko
                            ? taikoCentre
                            : u.AngleHint;

                        events.Add(new OsakiEvent { Time = u.Time, Angle = angle, Type = NoteType.Burst, Strength = u.Strength });
                        lastAngle = angle;
                        break;
                    }

                    case UnifiedKind.Hold:
                    {
                        float angle = ruleset == SourceRuleset.Mania ? column_angle(u.Column, keys) : u.AngleHint;
                        float endAngle = ruleset == SourceRuleset.Mania ? angle : u.EndAngleHint;

                        events.Add(new OsakiEvent
                        {
                            Time = u.Time, Angle = angle, EndAngle = endAngle,
                            Type = NoteType.Ribbon, Duration = u.Duration, Strength = u.Strength
                        });
                        lastAngle = endAngle;
                        break;
                    }

                    case UnifiedKind.Chain:
                    {
                        int gid = groupId++;
                        var echo = new OsakiEvent
                        {
                            Time = u.Time, Angle = u.AngleHint, Type = NoteType.Echo,
                            Duration = 0, Strength = u.Strength, GroupId = gid,
                            Chain = new List<OsakiEvent>()
                        };

                        if (u.ChainHints != null)
                            foreach (var (time, angle) in u.ChainHints)
                                echo.Chain.Add(new OsakiEvent { Time = time, Angle = angle, Type = NoteType.Echo, GroupId = gid, Strength = u.Strength });

                        events.Add(echo);
                        lastAngle = u.AngleHint;
                        break;
                    }

                    case UnifiedKind.Roll:
                    {
                        int gid = groupId++;
                        double interval = ruleset == SourceRuleset.Taiko ? taiko_stream_interval : catch_stream_interval;
                        int count = Math.Max(2, (int)Math.Ceiling(u.Duration / interval));

                        for (int i = 0; i < count; i++)
                        {
                            double t = u.Time + u.Duration * i / (count - 1);
                            float angle;

                            if (ruleset == SourceRuleset.Taiko)
                            {
                                // Drumroll: continuous rotation for smooth paddle movement.
                                angle = Angular.Wrap360(lastAngle + 360f * i / (count - 1));
                            }
                            else
                            {
                                angle = Angular.Lerp(u.AngleHint, u.EndAngleHint, count > 1 ? (float)i / (count - 1) : 0f);
                            }

                            events.Add(new OsakiEvent { Time = t, Angle = angle, Type = NoteType.Stream, GroupId = gid, Strength = u.Strength });
                        }

                        if (ruleset == SourceRuleset.Taiko)
                            lastAngle = Angular.Wrap360(lastAngle + 360f);
                        else
                            lastAngle = u.EndAngleHint;
                        break;
                    }

                    case UnifiedKind.Spinner:
                    {
                        events.Add(new OsakiEvent
                        {
                            Time = u.Time, Angle = lastAngle, Type = NoteType.Spin,
                            Duration = u.Duration, Strength = u.Strength
                        });
                        break;
                    }
                }
            }

            return events.OrderBy(e => e.Time).ToList();
        }
    }
}
