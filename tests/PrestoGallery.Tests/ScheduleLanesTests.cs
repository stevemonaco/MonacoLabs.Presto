using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

public sealed class ScheduleLanesTests
{
    [Fact]
    public void EventsThatOnlyTouchKeepTheWholeColumn() =>
        Assert.Equal([(0, 1), (0, 1)], ScheduleLanes.Assign([(540, 600), (600, 660)]));

    [Fact]
    public void OverlappingEventsShareTheColumnInTheOrderTheyStart() =>
        Assert.Equal([(1, 2), (0, 2)], ScheduleLanes.Assign([(570, 630), (540, 600)]));

    [Fact]
    public void AnEventTakesAFreedLaneAndTheClusterKeepsOneWidth() =>
        Assert.Equal([(0, 2), (1, 2), (1, 2), (0, 1)], ScheduleLanes.Assign([(540, 720), (540, 600), (600, 660), (720, 780)]));

    [Fact]
    public void NoTwoOverlappingEventsShareALane()
    {
        var random = new Random(7);
        for (var round = 0; round < 200; round++)
        {
            var spans = Enumerable.Range(0, 12).Select(_ => random.Next(0, 80) * 15).Select(start => (Start: start, End: start + (random.Next(2, 13) * 15))).ToArray();
            var lanes = ScheduleLanes.Assign(spans);
            for (var i = 0; i < spans.Length; i++)
            {
                Assert.InRange(lanes[i].Lane, 0, lanes[i].Lanes - 1);
                for (var j = 0; j < i; j++)
                {
                    if (spans[i].Start >= spans[j].End || spans[j].Start >= spans[i].End)
                        continue;
                    Assert.NotEqual(lanes[i].Lane, lanes[j].Lane);
                    Assert.Equal(lanes[i].Lanes, lanes[j].Lanes);
                }
            }
        }
    }

    [Theory]
    [InlineData(547, 60, 540)]
    [InlineData(548, 60, 555)]
    [InlineData(-40, 60, 0)]
    [InlineData(1430, 60, 1380)]
    public void AStartSnapsAndStaysInsideTheDay(double minutes, int length, int start) =>
        Assert.Equal(start, ScheduleEvent.SnapStart(minutes, length));

    [Theory]
    [InlineData(70, 540, 75)]
    [InlineData(5, 540, 30)]
    [InlineData(300, 1320, 120)]
    public void ALengthSnapsAndEndsTheSameDay(double minutes, int start, int length) =>
        Assert.Equal(length, ScheduleEvent.SnapLength(minutes, start));
}
