using System.Collections.Generic;

// The namespace is "Advising" because a namespace "Advice" would hide the Advice record.
namespace CityAdvisor.src.Core.Advising
{
    /// <summary>One domain of advice (services now; traffic, taxes and zoning later). It only reads the snapshot.</summary>
    public interface IAdvisor
    {
        IReadOnlyList<Advice> Evaluate(CitySnapshot city);
    }
}
