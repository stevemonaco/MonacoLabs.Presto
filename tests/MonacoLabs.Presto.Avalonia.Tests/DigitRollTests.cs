using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="DigitRoll"/>: a rolling number for content that draws its own digits.</summary>
public sealed class DigitRollTests : BridgeTestBase, IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;

    public DigitRollTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    void IDisposable.Dispose() => CultureInfo.CurrentCulture = _culture;

    [AvaloniaFact]
    public void AtRestItHasOneSettledColumnPerCharacter()
    {
        var roll = new DigitRoll(1234);

        Assert.Equal("1,234", roll.Text);
        Assert.Equal("1,234", Entering(roll));
        Assert.All(roll.Columns, column => Assert.True(column.IsAtRest));
    }

    [AvaloniaFact]
    public void OnlyTheChangedColumnsRollAndTheyEndSettled()
    {
        var roll = new DigitRoll(1234);
        var animation = Recipes.RollDigits(roll, 1294);
        Frames.Advance(60, 10);

        Assert.Equal([false, false, false, true, false], roll.Columns.Select(column => !column.IsAtRest));
        Assert.Equal(('3', '9'), (roll.Columns[3].Leaving!.Value, roll.Columns[3].Entering!.Value));
        RunUntil(() => animation.Completed);

        Assert.Equal(1294, roll.Value);
        Assert.Equal("1,294", Entering(roll));
        Assert.All(roll.Columns, column => Assert.True(column.IsAtRest && column.Leaving == column.Entering));
    }

    [AvaloniaTheory]
    [InlineData(5, 6, 1)]
    [InlineData(6, 5, -1)]
    public void BothCharactersMoveOneLineInTheDirectionItCounts(double from, double to, int direction)
    {
        var roll = new DigitRoll(from);
        Recipes.RollDigits(roll, to, duration: 400, ease: "linear");
        Frames.Advance(100, 10);

        var column = roll.Columns[0];
        Assert.Equal(direction, column.Direction);
        Assert.InRange(column.Progress, .2, .35);
        Assert.Equal(-direction * column.Progress, column.LeavingOffset);
        Assert.Equal(direction, column.EnteringOffset - column.LeavingOffset, 9);
    }

    [AvaloniaFact]
    public void ItPairsAndStaggersAsTheTextBlockFormDoes()
    {
        var block = new TextBlock { Text = "999" };
        Show(block);
        var roll = new DigitRoll(999);
        var (drawn, shown) = (Recipes.RollDigits(roll, 1000), Recipes.RollDigits(block, 1000));

        Assert.Equal([(null, '1'), (null, ','), ('9', '0'), ('9', '0'), ('9', '0')], roll.Columns.Select(c => (c.Leaving, c.Entering)));
        Assert.Equal(shown.Duration, drawn.Duration);
        Frames.Advance(100, 5);
        var opacities = shown.Targets.Cast<TextBlock>().Where(glyph => glyph.Parent is Panel { Children: var children } && children[^1] == glyph).Select(glyph => glyph.Opacity);
        Assert.Equal(opacities.Select(o => Math.Round(o, 6)), roll.Columns.Reverse().Select(c => Math.Round(c.Progress, 6)));
    }

    [AvaloniaFact]
    public void ALostDigitLeavesAndItsColumnGoes()
    {
        var roll = new DigitRoll(1000);
        var animation = Recipes.RollDigits(roll, 999);

        Assert.Equal(('1', (char?)null), (roll.Columns[0].Leaving!.Value, roll.Columns[0].Entering));
        RunUntil(() => animation.Completed);
        Assert.Equal(3, roll.Columns.Count);
    }

    [AvaloniaFact]
    public void RollingAgainMidRollStartsFromTheFirstEnd()
    {
        var roll = new DigitRoll(10);
        var first = Recipes.RollDigits(roll, 20, duration: 400);
        Frames.Advance(100, 10);
        var second = Recipes.RollDigits(roll, 35, duration: 400);

        Assert.True(first.Completed);
        Assert.Equal("20", string.Concat(roll.Columns.Select(c => c.Leaving)));
        Assert.Equal("35", Entering(roll));
        RunUntil(() => second.Completed);
        Assert.Equal("35", roll.Text);
    }

    [AvaloniaFact]
    public void ChangedIsRaisedOncePerFrameAndNotAtRest()
    {
        var roll = new DigitRoll(11);
        var raised = 0;
        roll.Changed += _ => raised++;
        var animation = Recipes.RollDigits(roll, 99);
        Assert.Equal(1, raised);

        for (var frame = 0; frame < 5; frame++)
        {
            raised = 0;
            Frames.Advance(16);
            Assert.InRange(raised, 0, 1);
        }
        Assert.Equal(1, raised);
        RunUntil(() => animation.Completed);
        raised = 0;
        Frames.Advance(200, 16);
        Assert.Equal(0, raised);
    }

    [AvaloniaFact]
    public void ReducedLandsOnTheFirstFrame()
    {
        Presto.Defaults.ReducedMotion = true;
        var roll = new DigitRoll(10);
        var animation = Recipes.RollDigits(roll, 42);
        Frames.Advance(16);

        Assert.True(animation.Completed);
        Assert.Equal("42", Entering(roll));
        Assert.All(roll.Columns, column => Assert.True(column.IsAtRest));
    }

    [AvaloniaFact]
    public void RollingToTheSameNumberCompletes()
    {
        var roll = new DigitRoll(7, "0.0");
        var animation = Recipes.RollDigits(roll, 7);
        Frames.Advance(32, 16);

        Assert.True(animation.Completed);
        Assert.Equal("7.0", Entering(roll));
    }

    [AvaloniaTheory]
    [InlineData("cancel", 1002)]
    [InlineData("muted complete", 1002)]
    [InlineData("revert", 998)]
    [InlineData("scope revert", 998)]
    public void CancelingSettlesAndRevertingGoesBack(string end, double value)
    {
        var roll = new DigitRoll(998);
        var scope = Presto.CreateScope();
        var animation = scope.Execute(_ => Recipes.RollDigits(roll, 1002));
        Frames.Advance(100, 10);
        var raised = 0;
        roll.Changed += _ => raised++;

        switch (end)
        {
            case "cancel":
                animation.Cancel();
                break;
            case "muted complete":
                animation.Complete(muteCallbacks: true);
                break;
            case "revert":
                animation.Revert();
                break;
            default:
                scope.Revert();
                break;
        }

        AssertAt(value);
        Assert.Equal(1, raised);
        var next = Recipes.RollDigits(roll, 7);
        animation.Revert();
        Assert.Equal(7, roll.Value);
        RunUntil(() => next.Completed);
        AssertAt(7);

        void AssertAt(double expected)
        {
            Assert.Equal(expected, roll.Value);
            Assert.Equal(expected.ToString("N0"), roll.Text);
            Assert.Equal(roll.Text, Entering(roll));
            Assert.All(roll.Columns, column => Assert.True(column.IsAtRest && column.Leaving == column.Entering));
        }
    }

    private static string Entering(DigitRoll roll) => string.Concat(roll.Columns.Select(column => column.Entering));
}
