namespace CityAdvisor.src.Core.Advising
{
    /// <summary>
    /// A money value in the arguments of an advice. Core has no game formatter: the texts turn it into the game's
    /// money text (for example "$1.2M") when they are built.
    /// </summary>
    public sealed record MoneyArg(float Value);

    /// <summary>A number with one decimal, without a plus sign, in the arguments of an advice. The texts write it in the language of the mod.</summary>
    public sealed record DecimalArg(float Value);

    /// <summary>2.7.0 G: an amount with cents, for a rate of money per tile (0.50). The texts write it with the game's cents format.</summary>
    public sealed record CentsArg(float Value);
}
