using System;
using System.Runtime.CompilerServices;
using CityChallenges.Logic;

namespace CityChallenges.Game
{
    /// <summary>
    /// The game members of the city paths: the reads of one month, the payment and the festival demand.
    /// Every member is read or written in its own step with its own try (ModLog.Try): a game update that breaks one
    /// benefit gives a NaN or no change for that part, and the medals and the other benefits still work.
    /// </summary>
    internal static class PathGame
    {
        /// <summary>The values of one month. Each one that the game cannot give is NaN (or -1 for the month).</summary>
        internal static PathReading ReadMonth()
        {
            var reading = new PathReading();
            reading.TotalMonths = Month(Value("path month", () => ReadTotalMonths()));
            reading.Population = Value("path population", () => ReadPopulation());
            reading.DebtInterest = Value("path debt interest", () => ReadDebtInterest());
            reading.TotalTaxRevenue = Value("path tax revenue", () => ReadTotalTaxRevenue());
            reading.TaxIndustry = Value("path industry tax", () => ReadTaxIncome(EstateTypeName.BI) + ReadTaxIncome(EstateTypeName.AI));
            reading.TaxCommerce = Value("path commerce tax", () => ReadTaxIncome(EstateTypeName.BR) + ReadTaxIncome(EstateTypeName.AR)
                + ReadTaxIncome(EstateTypeName.BO) + ReadTaxIncome(EstateTypeName.AO));
            reading.TaxMiddle = Value("path middle tax", () => ReadTaxIncome(EstateTypeName.MC));
            reading.ExpensesEducation = Value("path education cost", () => ReadExpenses(EstateTypeName.EDU));
            reading.ExpensesTraffic = Value("path traffic cost", () => ReadExpenses(EstateTypeName.TRA));
            reading.TransitCost = Value("path transit cost", () => ReadTransitCost());
            reading.LastLCMigration = Value("path LC migration", () => ReadLastMigration(true));
            reading.LastMCMigration = Value("path MC migration", () => ReadLastMigration(false));

            for (int i = 0; i < 3; i++)
            {
                int index = i;
                EstateTypeName type = ClassType(index);
                reading.Classes[index].Population = Value("path class population", () => ReadClassPopulation(type));
                reading.Classes[index].Demand = Value("path class demand", () => ReadClassDemand(type));
                reading.Classes[index].MaxDemand = Value("path class max demand", () => ReadClassMaxDemand(type));
            }
            return reading;
        }

        /// <summary>The city month now (the game's total months), or -1 when it cannot be read.</summary>
        internal static int TotalMonths()
        {
            return Month(Value("path month", () => ReadTotalMonths()));
        }

        /// <summary>Pays the amount into the city's cash. The amount is positive: it is charged as a negative charge.</summary>
        internal static void Pay(double amount)
        {
            if (!(amount > 0)) return;
            ModLog.Try("path payment", () => WritePay(amount));
        }

        /// <summary>Adds residential demand to LC (0), MC (1) or UC (2). The game keeps it under the class's cap.</summary>
        internal static void AddDemand(int classIndex, double amount)
        {
            if (!(amount > 0)) return;
            EstateTypeName type = ClassType(classIndex);
            ModLog.Try("path festival", () => WriteDemand(type, amount));
        }

        /// <summary>The value of one read. A read that fails is logged and gives NaN.</summary>
        private static double Value(string part, Func<double> read)
        {
            double value = double.NaN;
            ModLog.Try(part, () => value = read());
            return value;
        }

        /// <summary>A month from a read. NaN (not read) gives -1: no month is paid then.</summary>
        private static int Month(double value)
        {
            return double.IsNaN(value) || value < 0 ? -1 : (int)value;
        }

        private static EstateTypeName ClassType(int index)
        {
            switch (index)
            {
                case 0: return EstateTypeName.LC;
                case 1: return EstateTypeName.MC;
                default: return EstateTypeName.UC;
            }
        }

        /// <summary>
        /// The estate types the paths use. The game's own enum is only named inside the methods that touch the game,
        /// so this file loads even when one of the game's types is missing.
        /// </summary>
        internal enum EstateTypeName
        {
            LC, MC, UC, BR, AR, BO, AO, BI, AI, EDU, TRA
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int ReadTotalMonths()
        {
            return World._.totalMonths;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadPopulation()
        {
            return World._.population;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadDebtInterest()
        {
            return Budget._.debtInterest;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadTotalTaxRevenue()
        {
            return Budget._.totalTaxRevenue;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadTaxIncome(EstateTypeName type)
        {
            return World._.estateManager.Get(ToGame(type)).taxIncome;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadExpenses(EstateTypeName type)
        {
            return World._.estateManager.Get(ToGame(type)).expenses;
        }

        /// <summary>The sum of the cost of each transit line before ticket sales (the game's own list of lines).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadTransitCost()
        {
            double total = 0;
            foreach (TransitLineData line in TrafficManager._.transitBusLineData)
            {
                total += line.totalCost;
            }
            return total;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadLastMigration(bool lowIncome)
        {
            return lowIncome ? World._.economy.lastLCMigration : World._.economy.lastMCMigration;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadClassPopulation(EstateTypeName type)
        {
            return World._.estateManager.Get(ToGame(type)).population;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadClassDemand(EstateTypeName type)
        {
            return World._.estateManager.Get(ToGame(type)).demand;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double ReadClassMaxDemand(EstateTypeName type)
        {
            return World._.estateManager.Get(ToGame(type)).maxDemand;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void WritePay(double amount)
        {
            Budget._.Charge(-amount);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void WriteDemand(EstateTypeName type, double amount)
        {
            World._.estateManager.AddDemand(ToGame(type), (float)amount);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static EstateType ToGame(EstateTypeName type)
        {
            switch (type)
            {
                case EstateTypeName.LC: return EstateType.LC;
                case EstateTypeName.MC: return EstateType.MC;
                case EstateTypeName.UC: return EstateType.UC;
                case EstateTypeName.BR: return EstateType.BR;
                case EstateTypeName.AR: return EstateType.AR;
                case EstateTypeName.BO: return EstateType.BO;
                case EstateTypeName.AO: return EstateType.AO;
                case EstateTypeName.BI: return EstateType.BI;
                case EstateTypeName.AI: return EstateType.AI;
                case EstateTypeName.EDU: return EstateType.EDU;
                default: return EstateType.TRA;
            }
        }
    }
}
