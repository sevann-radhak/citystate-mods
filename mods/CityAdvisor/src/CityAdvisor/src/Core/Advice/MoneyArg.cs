namespace CityAdvisor.src.Core.Advising
{
    /// <summary>
    /// A money value in the arguments of an advice. Core has no game formatter: the texts turn it into the game's
    /// money text (for example "$1.2M") when they are built.
    /// </summary>
    public sealed record MoneyArg(float Value);
}
