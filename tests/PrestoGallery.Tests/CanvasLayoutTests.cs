using Avalonia;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class CanvasLayoutTests
{
    [Fact]
    public void FiveHundredCardsStandInTheirClustersOnTheBoardWithoutOverlapping()
    {
        var cards = CanvasLayout.Cards;
        var board = new Rect(CanvasLayout.Board);

        Assert.Equal(500, cards.Count);
        Assert.Equal(25, CanvasLayout.Clusters.Select(cluster => cluster.Name).Distinct().Count());
        Assert.All(CanvasLayout.Clusters, cluster =>
        {
            Assert.True(board.Contains(cluster.Bounds));
            Assert.DoesNotContain(CanvasLayout.Clusters, other => other != cluster && other.Bounds.Intersects(cluster.Bounds));
            var held = cards.Where(card => card.Cluster == cluster).ToList();
            Assert.Equal(20, held.Select(card => card.Title).Distinct().Count());
            Assert.All(held, card => Assert.True(card.Bounds.Top >= cluster.Bounds.Top + CanvasLayout.Header && cluster.Bounds.Contains(card.Bounds)));
        });
        Assert.All(cards, card => Assert.DoesNotContain(cards, other => other != card && other.Bounds.Intersects(card.Bounds)));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void TheNeighborIsTheNextCardThatWayAcrossClustersTooAndTheWayBackReturns(int across, int down)
    {
        var edge = 0;
        var crossings = 0;
        foreach (var card in CanvasLayout.Cards)
        {
            if (CanvasLayout.Neighbor(card, across, down) is not { } next)
            {
                edge++;
                continue;
            }
            Vector step = next.Bounds.Center - card.Bounds.Center;
            Assert.True(across == 1 ? step is { X: > 0 and < 400, Y: 0 } : step is { X: 0, Y: > 0 and < 400 }, $"{card.Title} to {next.Title} is {step}");
            Assert.Same(card, CanvasLayout.Neighbor(next, -across, -down));
            if (next.Cluster != card.Cluster)
                crossings++;
        }
        Assert.Equal(across == 1 ? 25 : 20, edge);
        Assert.Equal(across == 1 ? 100 : 80, crossings);
    }

    [Fact]
    public void ACardAndAClusterAreFoundByPosition()
    {
        Assert.All(CanvasLayout.Cards, card => Assert.Same(card, CanvasLayout.CardAt(card.Bounds.Center)));
        Assert.All(CanvasLayout.Clusters, cluster =>
        {
            var header = cluster.Bounds.TopLeft + new Point(10, 10);
            Assert.Same(cluster, CanvasLayout.ClusterAt(header));
            Assert.Null(CanvasLayout.CardAt(header));
        });
        Assert.Null(CanvasLayout.ClusterAt(new Point(1, 1)));
    }
}
