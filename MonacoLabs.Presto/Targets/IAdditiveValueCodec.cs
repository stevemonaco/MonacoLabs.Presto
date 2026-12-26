using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Targets;

/// <summary>
/// A reconciling codec that also puts the values of <see cref="Composition.Additive"/> and <see cref="Composition.Offset"/> tweens
/// in the shape of their property's additive base, such as a color amount spread over every stop of a gradient.
/// </summary>
public interface IAdditiveValueCodec : IReconcilingValueCodec
{
    /// <summary>
    /// Gives <paramref name="value"/> the kind and channel count of <paramref name="baseValue"/>, as an amount added to the base when
    /// <paramref name="amount"/> is true, else as a value that replaces it.
    /// </summary>
    /// <remarks>
    /// <paramref name="value"/> may be the number 0 of a missing amount. To grow the base into a richer shape the value brings, assign
    /// <paramref name="baseValue"/> new <see cref="DecomposedValue.Numbers"/>; the core then reshapes the group's other values onto it
    /// through this method.
    /// </remarks>
    void Reshape(DecomposedValue baseValue, DecomposedValue value, bool amount);
}
