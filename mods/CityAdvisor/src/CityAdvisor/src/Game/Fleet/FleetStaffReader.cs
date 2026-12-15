using CityAdvisor.src.Core.Fleet;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace CityAdvisor.src.Game.Fleet
{
    /// <summary>
    /// The workers each service vehicle needs, read at run time from TrafficManager (ambulanceWorkersPerVehicle,
    /// policeWorkersPerVehicle, garbageWorkersPerVehicle, schoolBusWorkersPerVehicle; static or instance, int or
    /// float). A field that is not found uses the game's known value (FleetCapacity) and is logged once.
    /// </summary>
    public static class FleetStaffReader
    {
        private static readonly Dictionary<FleetKind, string> FieldNames = new()
        {
            { FleetKind.Ambulance, "ambulanceWorkersPerVehicle" },
            { FleetKind.Police, "policeWorkersPerVehicle" },
            { FleetKind.Garbage, "garbageWorkersPerVehicle" },
            { FleetKind.SchoolBus, "schoolBusWorkersPerVehicle" },
        };

        private static readonly HashSet<FleetKind> logged = new();

        /// <summary>Workers per vehicle of a fleet. Null for buses (no staff rule).</summary>
        public static int? WorkersPerVehicle(FleetKind kind)
        {
            int? fallback = FleetCapacity.DefaultWorkersPerVehicle(kind);
            if (!fallback.HasValue || !FieldNames.TryGetValue(kind, out string name))
            {
                return null;
            }

            int? read = Read(name);
            if (!read.HasValue && logged.Add(kind))
            {
                Debug.Log("City Advisor: TrafficManager." + name + " not read; " + fallback.Value + " workers per vehicle is used.");
            }
            return read ?? fallback;
        }

        private static int? Read(string name)
        {
            try
            {
                const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
                FieldInfo field = typeof(TrafficManager).GetField(name, Flags);
                if (field == null)
                {
                    return null;
                }

                object owner = field.IsStatic ? null : TrafficManager._;
                if (!field.IsStatic && owner == null)
                {
                    return null;
                }

                object value = field.GetValue(owner);
                int result = value switch
                {
                    int i => i,
                    float f => Mathf.RoundToInt(f),
                    byte b => b,
                    short s => s,
                    _ => 0,
                };
                return result > 0 ? result : (int?)null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
