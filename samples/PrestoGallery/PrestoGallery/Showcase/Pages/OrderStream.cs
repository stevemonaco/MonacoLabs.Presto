using System.Runtime.InteropServices;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// Makes the orders and shipments of the Live orders page. It has no clock: the caller steps it, and the same seed and
/// steps give the same orders.
/// </summary>
public sealed class OrderStream(int seed)
{
    /// <summary>How long an order's arc is in flight, in milliseconds.</summary>
    public const double OrderFlight = 1800;

    /// <summary>How long a shipment's arc is in flight, in milliseconds.</summary>
    public const double ShipmentFlight = 6000;

    /// <summary>The most shipment arcs in flight at once.</summary>
    public const int ShipmentBudget = 8;

    /// <summary>The seconds <see cref="OrdersInSecond"/> remembers.</summary>
    public const int HistorySeconds = 60;

    /// <summary>The longest time one step covers, in milliseconds, which bounds its work to a second of orders.</summary>
    public const double MaxStep = 1000;

    public const int FlashSaleOrders = 1200;

    private const double FlashSaleLength = 4000;
    private const double ShipmentPace = 700;

    private static readonly City[] FulfillmentCenters = [.. City.All.Where(city => city.IsFulfillmentCenter)];
    private static readonly double TotalWeight = City.All.Sum(city => city.Weight);

    private readonly RandomGenerator _orderRandom = Utils.CreateSeededRandom(seed);
    private readonly RandomGenerator _shipmentRandom = Utils.CreateSeededRandom(seed + 1);
    private readonly List<Order> _made = [];
    private readonly Queue<double> _orderLandings = new();
    private readonly Queue<double> _shipmentLandings = new();
    private readonly int[] _history = new int[HistorySeconds];
    private double _time;
    private double _fraction;
    private double _nextShipment;
    private long _shipments;
    private City? _saleCity;
    private double _saleStart;
    private int _sold = FlashSaleOrders;

    /// <summary>Orders a second, from 1 to 2 000, without those of a flash sale.</summary>
    public double Rate { get; set => field = Math.Clamp(value, 1, 2000); } = 50;

    /// <summary>The most order arcs in flight at once; past it a new order is a glint.</summary>
    public int Budget { get; set; } = 100;

    /// <summary>Whether parcels leave the fulfillment centers, at a pace of their own.</summary>
    public bool ShowsShipments { get; set; }

    /// <summary>Every order made, shipments left out.</summary>
    public long Count { get; private set; }

    /// <summary>The orders made in the second under way (0) or in one of the 59 before it.</summary>
    public int OrdersInSecond(int secondsAgo)
    {
        var second = (long)(_time / 1000) - secondsAgo;
        return second < 0 ? 0 : _history[second % HistorySeconds];
    }

    /// <summary>Starts a spike of <see cref="FlashSaleOrders"/> extra orders from one city, in place of a sale still running.</summary>
    public void FlashSale()
    {
        _saleCity = PickCity(_orderRandom);
        _saleStart = _time;
        _sold = 0;
    }

    /// <summary>
    /// Makes the orders of the next <paramref name="elapsed"/> milliseconds in order of time, then the shipments. Time past
    /// <see cref="MaxStep"/> is skipped: its orders are never made, so they are not counted either.
    /// </summary>
    /// <returns>A buffer the next step overwrites.</returns>
    public ReadOnlySpan<Order> Step(double elapsed)
    {
        elapsed = Math.Min(elapsed, MaxStep);
        var end = _time + elapsed;
        _made.Clear();
        for (var second = (long)(_time / 1000) + 1; second <= (long)(end / 1000); second++)
            _history[second % HistorySeconds] = 0;

        MakeOrders(elapsed);
        MakeShipments(end);
        _time = end;
        return CollectionsMarshal.AsSpan(_made);
    }

    private void MakeOrders(double elapsed)
    {
        var perMillisecond = Rate / 1000;
        var due = _fraction + (elapsed * perMillisecond);
        var steady = 0;
        while (true)
        {
            var steadyOffset = steady < (int)due ? Math.Min((steady + 1 - _fraction) / perMillisecond, elapsed) : double.PositiveInfinity;
            var saleOffset = _sold < FlashSaleOrders ? Math.Max(NextSaleTime() - _time, 0) : double.PositiveInfinity;
            var offset = Math.Min(steadyOffset, saleOffset);
            if (offset > elapsed)
                break;

            City from;
            if (saleOffset < steadyOffset)
            {
                from = _saleCity!;
                _sold++;
            }
            else
            {
                from = PickCity(_orderRandom);
                steady++;
            }
            MakeOrder(from, offset);
        }
        _fraction = due - steady;
    }

    // Inverts the share sold, 1 - (1 - t^1.5)^6, which peaks early and tails off.
    private double NextSaleTime() =>
        _saleStart + (FlashSaleLength * Math.Pow(1 - Math.Pow(1 - ((_sold + 0.5) / FlashSaleOrders), 1 / 6.0), 1 / 1.5));

    private void MakeOrder(City from, double offset)
    {
        var time = _time + offset;
        var to = PickOtherCity(_orderRandom, from);
        var amount = Math.Round(6 + (300 * Math.Pow(_orderRandom(0, 1, 6), 3)), 2);
        Count++;
        _history[(long)(time / 1000) % HistorySeconds]++;
        _made.Add(new Order(Count, from, to, amount, OrderKind.Order, TakesArc(_orderLandings, Budget, time, OrderFlight), offset));
    }

    private void MakeShipments(double end)
    {
        if (!ShowsShipments)
        {
            _nextShipment = end;
            return;
        }

        for (; _nextShipment <= end; _nextShipment += ShipmentPace)
        {
            var from = FulfillmentCenters[(int)_shipmentRandom(0, FulfillmentCenters.Length - 1)];
            var to = PickOtherCity(_shipmentRandom, from);
            var hasArc = TakesArc(_shipmentLandings, ShipmentBudget, _nextShipment, ShipmentFlight);
            _made.Add(new Order(++_shipments, from, to, 0, OrderKind.Shipment, hasArc, _nextShipment - _time));
        }
    }

    private static bool TakesArc(Queue<double> landings, int budget, double departure, double flight)
    {
        while (landings.TryPeek(out var landing) && landing <= departure)
            landings.Dequeue();
        if (landings.Count >= budget)
            return false;
        landings.Enqueue(departure + flight);
        return true;
    }

    private static City PickOtherCity(RandomGenerator random, City other)
    {
        City city;
        do
        {
            city = PickCity(random);
        }
        while (city == other);
        return city;
    }

    private static City PickCity(RandomGenerator random)
    {
        var left = random(0, TotalWeight, 6);
        var index = 0;
        while (left > City.All[index].Weight)
            left -= City.All[index++].Weight;
        return City.All[index];
    }
}
