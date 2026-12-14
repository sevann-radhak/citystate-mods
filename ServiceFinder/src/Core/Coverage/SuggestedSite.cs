using System.Collections.Generic;

namespace ServiceFinder.src.Core.Coverage
{
    /// <summary>A place where a new building of one service would serve the most lots without service. Pure logic.</summary>
    public readonly struct SuggestedSite
    {
        /// <summary>Within this distance of an existing building of the service, the site is not a new place.</summary>
        public const float ExistingRadiusMeters = 150f;

        public SuggestedSite(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float X { get; }
        public float Y { get; }
        public float Z { get; }

        /// <summary>
        /// One service: the demand-weighted centre of the lots that lack it (uncovered or far). When that centre
        /// is within 150 m of an existing building of the service, the centre of the far lots only is used instead.
        /// Returns false when no suggestion is useful.
        /// </summary>
        /// <param name="lots">Lots with a need for this service that is uncovered or far.</param>
        /// <param name="service">The service to look for.</param>
        /// <param name="existing">Positions of the existing buildings of this service (x, y, z).</param>
        public static bool TryFind(IEnumerable<LotNeedSnapshot> lots, CoverageService service,
            IEnumerable<(float X, float Y, float Z)> existing, out SuggestedSite site)
        {
            site = default;
            Centre all = Centre.Of(lots, service, farOnly: false);
            if (!all.HasWeight)
            {
                return false;
            }

            List<(float X, float Y, float Z)> buildings = new(existing);
            if (NearAny(all, buildings))
            {
                Centre far = Centre.Of(lots, service, farOnly: true);
                if (!far.HasWeight || NearAny(far, buildings))
                {
                    return false;
                }

                all = far;
            }

            site = new SuggestedSite(all.X, all.Y, all.Z);
            return true;
        }

        private static bool NearAny(Centre c, List<(float X, float Y, float Z)> buildings)
        {
            foreach ((float X, float Y, float Z) b in buildings)
            {
                float dx = b.X - c.X;
                float dz = b.Z - c.Z;
                if ((dx * dx) + (dz * dz) <= ExistingRadiusMeters * ExistingRadiusMeters)
                {
                    return true;
                }
            }
            return false;
        }

        private struct Centre
        {
            public float X, Y, Z;
            public float Weight;

            public readonly bool HasWeight => Weight > 0f;

            public static Centre Of(IEnumerable<LotNeedSnapshot> lots, CoverageService service, bool farOnly)
            {
                Centre c = default;
                foreach (LotNeedSnapshot lot in lots)
                {
                    foreach (ServiceNeed need in lot.Needs)
                    {
                        if (need.Service != service || need.Users <= 0f || !(need.IsUncovered || need.IsFar))
                        {
                            continue;
                        }
                        if (farOnly && !need.IsFar)
                        {
                            continue;
                        }

                        c.X += lot.X * need.Users;
                        c.Y += lot.Y * need.Users;
                        c.Z += lot.Z * need.Users;
                        c.Weight += need.Users;
                    }
                }

                if (c.Weight > 0f)
                {
                    c.X /= c.Weight;
                    c.Y /= c.Weight;
                    c.Z /= c.Weight;
                }
                return c;
            }
        }
    }
}
