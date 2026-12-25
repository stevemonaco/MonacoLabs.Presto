using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Tests;

public sealed class ParticleCurveTests
{
    [Fact]
    public void ATwoStopCurveMatchesTheEasedLerpBitForBit()
    {
        Ease[] eases = [Eases.None, Eases.OutQuad, Eases.OutBack(), new Spring().Ease, t => .1 + t * .7];
        foreach (var ease in eases)
        {
            var curve = new ParticleCurve(3.3, -7.1, ease);
            for (var i = 0; i <= 1000; i++)
                Assert.Equal(3.3 + (-7.1 - 3.3) * ease(i / 1000d), curve.At(i / 1000d));
        }
    }

    [Fact]
    public void ACurveHoldsItsEndValuesOutsideItsStops()
    {
        Ease offset = t => .5 + t;
        var curve = ParticleCurve.Through((.25, 4), (.75, 8, offset));

        Assert.Equal(4, curve.At(0));
        Assert.Equal(4, curve.At(.2499));
        Assert.Equal(6, curve.At(.25));
        Assert.Equal(10, curve.At(.75));
        Assert.Equal(8, curve.At(.7501));
        Assert.Equal(8, curve.At(1));
        Assert.Equal(5, ParticleCurve.Through((.5, 5)).At(.5));
    }

    [Fact]
    public void EachStopEasesFromTheOneBefore()
    {
        var curve = ParticleCurve.Through((0, 0), (.25, 8, Eases.OutQuad), (.5, 4), (1, 0, "inQuad"));

        Assert.Equal(8 * Eases.OutQuad(.5), curve.At(.125));
        Assert.Equal(6, curve.At(.375));
        Assert.Equal(4 - 4 * Eases.InQuad(.5), curve.At(.75));
    }

    [Fact]
    public void EqualAgesStepToTheLaterStopAtTheirAge()
    {
        var middle = ParticleCurve.Through((0, 1), (.5, 1), (.5, 5), (1, 5));
        Assert.Equal(1, middle.At(.4999));
        Assert.Equal(5, middle.At(.5));

        var ends = ParticleCurve.Through((0, 1), (0, 2), (1, 2), (1, 3));
        Assert.Equal(2, ends.At(0));
        Assert.Equal(2, ends.At(.999));
        Assert.Equal(3, ends.At(1));
    }

    [Fact]
    public void StopsNeedAgesFrom0To1InOrder()
    {
        Assert.Throws<ArgumentException>("stops", () => ParticleCurve.Through());
        Assert.Throws<ArgumentException>("stops", () => ParticleCurve.Through((-.1, 0), (1, 1)));
        Assert.Throws<ArgumentException>("stops", () => ParticleCurve.Through((0, 0), (1.1, 1)));
        Assert.Throws<ArgumentException>("stops", () => ParticleCurve.Through((0, 0), (double.NaN, 1)));
        Assert.Throws<ArgumentException>("stops", () => ParticleCurve.Through((.5, 0), (.4, 1)));
        Assert.Throws<ArgumentException>("stops", () => new ParticleGradient());
    }

    [Fact]
    public void FromToAndEaseReadTheEndStopsAndEaseReplacesTheLastOneInACopy()
    {
        var curve = ParticleCurve.Through((.1, 2), (.25, 9, Eases.OutQuad), (1, 3, "inQuad"));
        var changed = curve with { Ease = Eases.None };

        Assert.Equal((2, 3), (curve.From, curve.To));
        Assert.Equal([.1, .25, 1], curve.Stops.Select(stop => stop.Age));
        Assert.Equal("inQuad", curve.Ease.Raw);
        Assert.Equal(9 - 6 * .25, curve.At(.625));
        Assert.Equal(6, changed.At(.625));
    }

    [Fact]
    public void CurvesAndRampsCompareByTheirStops()
    {
        var curve = ParticleCurve.Through((0, 2), (1, 3, "inQuad"));
        Assert.Equal(new(2, 3, "inQuad"), curve);
        Assert.Equal(new ParticleCurve(2, 3, "inQuad").GetHashCode(), curve.GetHashCode());
        Assert.NotEqual(new(2, 3), curve);
        Assert.NotEqual(new(2, 4, "inQuad"), curve);

        var ramp = new ParticleGradient((0, new(1, 2, 3)), (1, new(4, 5, 6)));
        Assert.Equal(new((0, new(1, 2, 3)), (1, new(4, 5, 6))), ramp);
        Assert.Equal(new ParticleGradient((0, new(1, 2, 3)), (1, new(4, 5, 6))).GetHashCode(), ramp.GetHashCode());
        Assert.NotEqual(new((0, new(1, 2, 3)), (1, new(4, 5, 7))), ramp);
    }

    [Fact]
    public void ARampMixesStraightThroughItsStops()
    {
        var ramp = new ParticleGradient((0, new(200, 100, 0)), (.5, new(0, 100, 200, 0), Eases.OutQuad), (.5, new(10, 20, 30)), (.8, new(40, 50, 60)));

        Assert.Equal(new(50, 100, 150, .25), ramp.At(.25));
        Assert.Equal(new(10, 20, 30), ramp.At(.5));
        Assert.Equal(new(40, 50, 60), ramp.At(1));
    }
}
