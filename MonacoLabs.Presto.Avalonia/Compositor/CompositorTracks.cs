using System.Numerics;
using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;

namespace MonacoLabs.Presto.Compositor;

/// <summary>Puts a <see cref="CompiledTrack"/> on a composition visual or brush, either as a running animation or as one direct write.</summary>
internal static class CompositorTracks
{
    public static readonly TimeSpan MinimumDuration = TimeSpan.FromMilliseconds(1);

    /// <summary>Builds the composition animation <paramref name="track"/> compiles into, typed after the property it drives.</summary>
    public static KeyFrameAnimation Build(CompositionObject target, CompiledTrack track)
    {
        var compositor = target.Compositor;
        KeyFrameAnimation animation;
        switch (track.Address.Member)
        {
            case null when track.Kind is CompositorTrackKind.Translation or CompositorTrackKind.Scale:
                var vector = compositor.CreateVector3DKeyFrameAnimation();
                for (var i = 0; i < track.Keys.Length; i++)
                {
                    var value = track.Values[i];
                    vector.InsertKeyFrame(track.Keys[i], new Vector3D(value[0], value[1], value[2]), track.Easings[i]);
                }
                animation = vector;
                break;
            case null when track.Kind == CompositorTrackKind.Orientation:
                var quaternion = compositor.CreateQuaternionKeyFrameAnimation();
                for (var i = 0; i < track.Keys.Length; i++)
                    quaternion.InsertKeyFrame(track.Keys[i], QuaternionOf(track.Values[i]), track.Easings[i]);
                animation = quaternion;
                break;
            case null:
                var scalar = compositor.CreateScalarKeyFrameAnimation();
                for (var i = 0; i < track.Keys.Length; i++)
                    scalar.InsertKeyFrame(track.Keys[i], (float)track.Values[i][0], track.Easings[i]);
                animation = scalar;
                break;
            case "Color":
                var color = compositor.CreateColorKeyFrameAnimation();
                for (var i = 0; i < track.Keys.Length; i++)
                    color.InsertKeyFrame(track.Keys[i], ColorOf(track.Values[i], 0), track.Easings[i]);
                animation = color;
                break;
            case "StartPoint" or "EndPoint" or "Center" or "GradientOrigin":
                var point = compositor.CreateRelativePointKeyFrameAnimation();
                for (var i = 0; i < track.Keys.Length; i++)
                    point.InsertKeyFrame(track.Keys[i], PointOf(track.Values[i], 0), track.Easings[i]);
                animation = point;
                break;
            case "RadiusX" or "RadiusY":
                var radius = compositor.CreateRelativeScalarKeyFrameAnimation();
                for (var i = 0; i < track.Keys.Length; i++)
                    radius.InsertKeyFrame(track.Keys[i], ScalarOf(track.Values[i], 0), track.Easings[i]);
                animation = radius;
                break;
            default:
                var number = compositor.CreateDoubleKeyFrameAnimation();
                for (var i = 0; i < track.Keys.Length; i++)
                    number.InsertKeyFrame(track.Keys[i], track.Values[i][0], track.Easings[i]);
                animation = number;
                break;
        }

        // The setter validates the duration it is replacing rather than the one coming in, so the 1 ms floor is ours to hold.
        animation.Duration = track.Duration < MinimumDuration ? MinimumDuration : track.Duration;
        animation.DelayTime = track.Delay;
        // Shows the from value through the delay, as a UI-thread animation renders it at creation.
        animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        animation.Direction = track.Direction;
        animation.IterationCount = track.IterationCount;
        animation.IterationBehavior = track.Forever ? AnimationIterationBehavior.Forever : AnimationIterationBehavior.Count;
        return animation;
    }

    /// <summary>What <paramref name="kind"/> was last written, which a running animation does not change.</summary>
    public static double[] Read(CompositionVisual element, CompositorTrackKind kind) => kind switch
    {
        CompositorTrackKind.Translation => [element.Translation.X, element.Translation.Y, element.Translation.Z],
        CompositorTrackKind.Scale => [element.Scale.X, element.Scale.Y, element.Scale.Z],
        _ => [element.RotationAngle],
    };

    /// <summary>Writes one composition property directly, which is also what detaches any animation still holding it.</summary>
    public static void Write(CompositionVisual element, CompositorTrackKind kind, double[] value)
    {
        // The client setter's equality guard drops an unchanged write, so the discarded first write is what puts the real one on the wire.
        switch (kind)
        {
            case CompositorTrackKind.Translation:
                element.Translation = new Vector3D(value[0] + 1, value[1], value[2]);
                element.Translation = new Vector3D(value[0], value[1], value[2]);
                break;
            case CompositorTrackKind.Scale:
                element.Scale = new Vector3D(value[0] + 1, value[1], value[2]);
                element.Scale = new Vector3D(value[0], value[1], value[2]);
                break;
            case CompositorTrackKind.RotationAngle:
                element.RotationAngle = (float)value[0] + 1;
                element.RotationAngle = (float)value[0];
                break;
            case CompositorTrackKind.Orientation:
                element.Orientation = default;
                element.Orientation = QuaternionOf(value);
                break;
            default:
                element.Opacity = (float)value[0] + 1;
                element.Opacity = (float)value[0];
                break;
        }
    }

    /// <summary>Writes <paramref name="member"/> of a composition brush or gradient stop directly, past the same equality guard.</summary>
    public static void Write(CompositionObject target, string member, double[] value)
    {
        for (var bump = 1; bump >= 0; bump--)
        {
            switch (member, target)
            {
                case ("Color", CompositionGradientStop stop):
                    stop.Color = ColorOf(value, bump);
                    break;
                case ("Color", _):
                    ((CompositionSolidColorBrush)target).Color = ColorOf(value, bump);
                    break;
                case ("Offset", _):
                    ((CompositionGradientStop)target).Offset = value[0] + bump;
                    break;
                case ("Opacity", _):
                    ((CompositionBrush)target).Opacity = value[0] + bump;
                    break;
                case ("Angle", _):
                    ((CompositionConicGradientBrush)target).Angle = value[0] + bump;
                    break;
                case ("StartPoint", _):
                    ((CompositionLinearGradientBrush)target).StartPoint = PointOf(value, bump);
                    break;
                case ("EndPoint", _):
                    ((CompositionLinearGradientBrush)target).EndPoint = PointOf(value, bump);
                    break;
                case ("Center", CompositionConicGradientBrush conic):
                    conic.Center = PointOf(value, bump);
                    break;
                case ("Center", _):
                    ((CompositionRadialGradientBrush)target).Center = PointOf(value, bump);
                    break;
                case ("GradientOrigin", _):
                    ((CompositionRadialGradientBrush)target).GradientOrigin = PointOf(value, bump);
                    break;
                case ("RadiusX", _):
                    ((CompositionRadialGradientBrush)target).RadiusX = ScalarOf(value, bump);
                    break;
                default:
                    ((CompositionRadialGradientBrush)target).RadiusY = ScalarOf(value, bump);
                    break;
            }
        }
    }

    private static Quaternion QuaternionOf(double[] value) => new((float)value[0], (float)value[1], (float)value[2], (float)value[3]);

    private static Color ColorOf(double[] value, int bump) => Color.FromUInt32((uint)value[0] ^ (uint)bump);

    private static RelativePoint PointOf(double[] value, int bump) => new(value[0] + bump, value[1], (RelativeUnit)value[2]);

    private static RelativeScalar ScalarOf(double[] value, int bump) => new(value[0] + bump, (RelativeUnit)value[1]);
}
