using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class OrderStreamTests
{
    private const double Frame = 1000 / 60.0;

    [Fact]
    public void CitiesSpanTheGlobeWithAFewFulfillmentCenters()
    {
        Assert.All(City.All, city =>
        {
            Assert.InRange(city.Latitude, -90, 90);
            Assert.InRange(city.Longitude, -180, 180);
            Assert.True(city.Weight > 0);
        });
        Assert.Distinct(City.All.Select(city => city.Name));
        Assert.InRange(City.All.Count(city => city.IsFulfillmentCenter), 4, 6);
    }

    [Fact]
    public void TheSameSeedAndStepsGiveTheSameOrders()
    {
        static List<Order> Make(int seed)
        {
            var stream = new OrderStream(seed) { ShowsShipments = true };
            var orders = Run(stream, 2000, Frame);
            stream.FlashSale();
            orders.AddRange(Run(stream, 2000, Frame));
            return orders;
        }

        Assert.Equal(Make(7), Make(7));
        Assert.NotEqual(Make(7), Make(8));
    }

    [Theory]
    [InlineData(1, Frame)]
    [InlineData(1, 130)]
    [InlineData(1, 1000)]
    [InlineData(50, Frame)]
    [InlineData(50, 130)]
    [InlineData(50, 1000)]
    [InlineData(2000, 0.1)]
    [InlineData(2000, Frame)]
    [InlineData(2000, 1000)]
    public void EveryOrderIsCountedAtTheRateHoweverTimeIsCut(double rate, double step)
    {
        var stream = new OrderStream(7) { Rate = rate };

        var orders = Run(stream, 10_500, step, out var elapsed);

        Assert.Equal(orders.Count, stream.Count);
        Assert.Equal(Enumerable.Range(1, orders.Count).Select(i => (long)i), orders.Select(order => order.Sequence));
        Assert.InRange(stream.Count, (rate * elapsed / 1000) - 1.0001, (rate * elapsed / 1000) + 0.0001);
    }

    [Fact]
    public void ARateChangeKeepsTheFractionOfAnOrder()
    {
        var stream = new OrderStream(7) { Rate = 1 };
        Assert.Empty(stream.Step(900).ToArray());

        stream.Rate = 2;

        Assert.Equal(50, Assert.Single(stream.Step(100).ToArray()).Offset, 6);
    }

    [Fact]
    public void OffsetsRunForwardWithinTheStep()
    {
        var stream = new OrderStream(7) { Rate = 2000 };
        stream.FlashSale();
        for (var i = 0; i < 100; i++)
        {
            var offsets = stream.Step(Frame).ToArray().Select(order => order.Offset).ToArray();
            Assert.Equal(offsets.Order(), offsets);
            Assert.All(offsets, offset => Assert.InRange(offset, 0, Frame));
        }
    }

    [Theory]
    [InlineData(50, 100)]
    [InlineData(200, 100)]
    [InlineData(2000, 100)]
    [InlineData(2000, 0)]
    public void AnOrderGetsAnArcExactlyWhenTheBudgetHasRoom(double rate, int budget)
    {
        var stream = new OrderStream(7) { Rate = rate, Budget = budget };
        var landings = new List<double>();
        var time = 0.0;
        for (var i = 0; i < 300; i++)
        {
            foreach (var order in stream.Step(Frame))
            {
                var departure = time + order.Offset;
                landings.RemoveAll(landing => landing <= departure);
                Assert.Equal(landings.Count < budget, order.HasArc);
                if (order.HasArc)
                    landings.Add(departure + OrderStream.OrderFlight);
            }
            time += Frame;
        }
    }

    [Fact]
    public void LoweringTheBudgetLowersNewArcsAndNotTheCount()
    {
        var full = new OrderStream(7) { Rate = 2000 };
        var lowered = new OrderStream(7) { Rate = 2000 };
        Run(full, 2000, Frame);
        Run(lowered, 2000, Frame);

        lowered.Budget = 50;
        var fullArcs = Run(full, 5000, Frame).Count(order => order.HasArc);
        var loweredArcs = Run(lowered, 5000, Frame).Count(order => order.HasArc);

        Assert.InRange(loweredArcs, 1, fullArcs - 1);
        Assert.Equal(full.Count, lowered.Count);
    }

    [Fact]
    public void ShipmentsLeaveTheOrdersAndTheCountUnchanged()
    {
        var without = new OrderStream(7);
        var with = new OrderStream(7) { ShowsShipments = true };

        var orders = Run(without, 30_000, Frame);
        var mixed = Run(with, 30_000, Frame);
        with.ShowsShipments = false;
        var after = Run(with, 1000, Frame);

        Assert.Equal(orders, mixed.Where(order => order.Kind == OrderKind.Order));
        Assert.Equal(Run(without, 1000, Frame), after);
        Assert.Equal(without.Count, with.Count);
    }

    [Fact]
    public void ShipmentsLeaveFulfillmentCentersAtTheirOwnPaceAndBudget()
    {
        static Order[] Shipments(double rate) =>
            [.. Run(new OrderStream(7) { Rate = rate, ShowsShipments = true }, 30_000, 100).Where(order => order.Kind == OrderKind.Shipment)];

        var shipments = Shipments(1);

        Assert.Equal(shipments, Shipments(2000));
        Assert.All(shipments, shipment => Assert.True(shipment.From.IsFulfillmentCenter));
        Assert.All(shipments, shipment => Assert.NotEqual(shipment.From, shipment.To));
        Assert.All(shipments.Take(OrderStream.ShipmentBudget), shipment => Assert.True(shipment.HasArc));
        Assert.False(shipments[OrderStream.ShipmentBudget].HasArc);
    }

    [Fact]
    public void AFlashSaleSpikesFromOneCityAndIsCounted()
    {
        var stream = new OrderStream(7) { Rate = 1 };
        stream.FlashSale();

        var seconds = Enumerable.Range(0, 6).Select(_ => stream.Step(1000).ToArray()).ToArray();

        var orders = seconds.SelectMany(second => second).ToArray();
        Assert.Equal(OrderStream.FlashSaleOrders + 6, stream.Count);
        Assert.Equal(stream.Count, orders.Length);
        Assert.True(orders.GroupBy(order => order.From).Max(city => city.Count()) >= OrderStream.FlashSaleOrders);
        Assert.True(seconds[0].Length > seconds[1].Length && seconds[1].Length > seconds[2].Length && seconds[2].Length > seconds[3].Length);
        Assert.Single(seconds[5]);
    }

    [Fact]
    public void AnOrderGoesToAnotherCity()
    {
        var stream = new OrderStream(7) { Rate = 2000 };
        stream.FlashSale();
        Assert.All(Run(stream, 5000, Frame), order => Assert.NotEqual(order.From, order.To));
    }

    [Fact]
    public void TheHistoryHoldsTheOrdersOfTheLastMinute()
    {
        var stream = new OrderStream(7) { Rate = 3 };
        Run(stream, 40_000, 100);
        Assert.Equal(stream.Count, History(stream).Sum());

        stream.Rate = 20;
        Run(stream, 50_500, 100);

        var history = History(stream);
        Assert.InRange(history[0], 9, 11);
        Assert.All(history[1..50], count => Assert.InRange(count, 19, 21));
        Assert.All(history[51..], count => Assert.InRange(count, 2, 4));
        Assert.Equal(stream.Count - (3 * 31), history.Sum(), 1.0);

        static int[] History(OrderStream stream) =>
            [.. Enumerable.Range(0, OrderStream.HistorySeconds).Select(stream.OrdersInSecond)];
    }

    [Fact]
    public void ALongStepMakesAndCountsOneSecondOfOrders()
    {
        var stream = new OrderStream(7) { Rate = 2000 };

        var made = stream.Step(3_600_000).Length;

        Assert.Equal(2000, made);
        Assert.Equal(made, stream.Count);
    }

    [Fact]
    public void AWarmStepAllocatesNothing()
    {
        var stream = new OrderStream(7) { Rate = 2000, ShowsShipments = true };
        stream.FlashSale();
        for (var i = 0; i < 600; i++)
            stream.Step(Frame);
        stream.FlashSale();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 600; i++)
            stream.Step(Frame);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static List<Order> Run(OrderStream stream, double duration, double step) => Run(stream, duration, step, out _);

    private static List<Order> Run(OrderStream stream, double duration, double step, out double elapsed)
    {
        var orders = new List<Order>();
        for (elapsed = 0; elapsed < duration; elapsed += step)
            orders.AddRange(stream.Step(step));
        return orders;
    }
}
