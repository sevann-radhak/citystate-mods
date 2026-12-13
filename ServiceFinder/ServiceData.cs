using System.Collections.Generic;
using UnityEngine;

namespace ServiceFinder
{
    public enum Sev { Ok = 0, Info = 1, Warn = 2, Crit = 3 }

    // What is wrong with one building, and how to fix it (rules from SPEC-v2).
    public class Diagnosis
    {
        public readonly Sev sev;
        public readonly string title, cause, fix;

        public Diagnosis(Sev sev, string title, string cause, string fix)
        {
            this.sev = sev;
            this.title = title;
            this.cause = cause;
            this.fix = fix;
        }
    }

    // One group of services: a card in the panel and a filter for the map.
    public class Category
    {
        public readonly string key, name;
        public readonly Color color;
        public readonly bool utility;          // Energy, water, waste: one city-wide network load
        public readonly List<Building> items = new();
        public Sprite icon;
        public float users, capacity;          // Open buildings only (not utilities)
        public float networkLoad;              // Utilities only: 0..1+ from the game
        public int crit, warn;

        public Category(string key, string name, Color color, bool utility)
        {
            this.key = key;
            this.name = name;
            this.color = color;
            this.utility = utility;
        }

        public int Count => items.Count;

        // 0..1+ : utilities use the network load, other groups users / capacity.
        public float Usage => utility ? networkLoad : (capacity > 0f ? users / capacity : 0f);
    }

    // One public service building.
    public class Building
    {
        public LotUnit lu;
        public Category cat;
        public string shortName;   // Name from the game, e.g. "Educación primaria"
        public string name;        // Short name with number, e.g. "Educación primaria #7"
        public string chip;        // Text of the label chip on the map
        public Vector3 pos;
        public bool built, open;
        public float users, capacity, usage, funding, layoutYield, workers, jobs;
        public Diagnosis dx;
        public Color statusColor;
    }

    // Buildings with the same problem, shown as one card in the Problemas tab.
    public class ProblemGroup
    {
        public Category cat;
        public string key, title, cause, fix;
        public Sev sev;
        public readonly List<Building> items = new();
    }

    // Reads the city once per scan and works out the status of every service building.
    public class ServiceData
    {
        public const int Edu = 0, Health = 1, Sec = 2, Pow = 3, Wat = 4, Was = 5, Park = 6, Trans = 7;

        public readonly Category[] categories;
        public readonly List<Building> buildings = new();
        public readonly List<ProblemGroup> problems = new();
        public int crit, warn;

        private static readonly Color Grey = new(0.54f, 0.59f, 0.58f);

        public ServiceData()
        {
            categories = new[]
            {
                new Category("edu", "Educación", Hex("#5b9cff"), false),
                new Category("health", "Salud", Hex("#ff7eb6"), false),
                new Category("sec", "Seguridad", Hex("#9b9bff"), false),
                new Category("pow", "Energía", Hex("#ffd84a"), true),
                new Category("wat", "Agua", Hex("#38e1ef"), true),
                new Category("was", "Residuos", Hex("#c49a6c"), true),
                new Category("park", "Parques", Hex("#6fdc6a"), false),
                new Category("trans", "Transporte", Hex("#ff9a3c"), false),
            };
        }

        public static Color Hex(string html)
        {
            _ = ColorUtility.TryParseHtmlString(html, out Color c);
            return c;
        }

        // The game's own colours: blue low use, green good, gold almost full, red over capacity.
        public static Color UsageColor(float u)
        {
            ColorManager cm = ColorManager._;
            if (u > 1.05f)
            {
                return cm != null ? cm.lightRedSG : new Color(1f, 0.35f, 0.3f);
            }

            if (u >= 0.95f)
            {
                return cm != null ? cm.lightGoldSG : new Color(1f, 0.85f, 0.3f);
            }

            return u >= 0.5f
                ? cm != null ? cm.lightGreenSG : new Color(0.4f, 0.9f, 0.4f)
                : cm != null ? cm.lightBlueSG : new Color(0.3f, 0.6f, 1f);
        }

        public static string NetworkName(string key)
        {
            return key switch
            {
                "pow" => "Red eléctrica",
                "wat" => "Red de agua",
                _ => "Red de residuos",
            };
        }

        public void Scan()
        {
            foreach (Category c in categories)
            {
                c.items.Clear();
                c.users = c.capacity = 0f;
                c.crit = c.warn = 0;
            }
            buildings.Clear();
            problems.Clear();
            crit = warn = 0;

            MainInterface ui = MainInterface._;
            categories[Pow].networkLoad = ui != null ? ui.powerLoad : 0f;
            categories[Wat].networkLoad = ui != null ? ui.waterLoad : 0f;
            categories[Was].networkLoad = ui != null ? ui.wasteLoad : 0f;
            foreach (Category c in categories)
            {
                c.icon = IconFor(c.key);
            }

            LotUnit[] lots = LotManager.lots;
            if (lots == null)
            {
                return;
            }

            bool bankrupt = Budget._ != null && Budget._.IsBankrupt();
            Dictionary<string, int> counter = new();

            foreach (LotUnit lu in lots)
            {
                // Same filter as the game's own building inspector: service lots that are not a plan only.
                if (lu == null || lu.rci != RCI.S || lu.data.state == LotState.Provisional)
                {
                    continue;
                }

                Category cat = CategoryOf(lu);
                if (cat == null)
                {
                    continue;
                }

                Building b = new()
                {
                    lu = lu,
                    cat = cat,
                    pos = lu.data.center,
                    shortName = DisplayName(lu)
                };
                _ = counter.TryGetValue(b.shortName, out int n);
                n++;
                counter[b.shortName] = n;
                b.name = b.shortName + " #" + n;

                b.built = lu.data.state == LotState.Built;
                b.open = b.built && lu.data.booleans[6];
                b.workers = lu.data.workers;
                b.jobs = lu.data.jobs;
                b.capacity = cat.utility ? 0f : lu.GetServiceCapacity();
                b.users = cat.utility ? 0f : lu.data.residents;
                b.usage = cat.utility ? cat.networkLoad : b.users / Mathf.Max(b.capacity, 1f);
                b.funding = Budget._ != null ? Budget._.GetGlobalFunding(lu.estate) : 100f;
                b.layoutYield = lu.realtime.layoutYield;

                b.dx = Diagnose(b, bankrupt);
                // Grey for buildings without service (closed, not built); red for other critical ones.
                b.statusColor = !b.open ? Grey : (b.dx.sev == Sev.Crit ? UsageColor(2f) : UsageColor(b.usage));
                b.chip = b.open ? Mathf.RoundToInt(b.usage * 100f) + " %" : "Sin servicio";

                cat.items.Add(b);
                buildings.Add(b);
                if (b.open && !cat.utility)
                {
                    cat.users += b.users;
                    cat.capacity += b.capacity;
                }
                if (b.dx.sev == Sev.Crit) { cat.crit++; crit++; }
                else if (b.dx.sev == Sev.Warn) { cat.warn++; warn++; }
            }
            BuildProblems();
        }

        // First rule that matches wins.
        private static Diagnosis Diagnose(Building b, bool bankrupt)
        {
            LotUnit lu = b.lu;
            if (lu.data.state == LotState.Constructing)
            {
                return new Diagnosis(Sev.Info, "En construcción", "La obra sigue en curso.", "");
            }

            if (lu.data.state == LotState.Upgrading)
            {
                return new Diagnosis(Sev.Info, "Ampliando", "Se está ampliando.", "");
            }

            if (lu.data.state == LotState.Vacant)
            {
                return new Diagnosis(Sev.Info, "Vacío", "No hay edificio.", "");
            }

            if (!b.built)
            {
                return new Diagnosis(Sev.Crit, "Abandonado", "El edificio no funciona.", "Revisa energía, agua y calle; reconstruye si hace falta.");
            }

            if (!b.open)
            {
                if (bankrupt && !b.cat.utility)
                {
                    return new Diagnosis(Sev.Crit, "Cerrado", "La ciudad está en bancarrota: el juego cierra los servicios.", "Sube impuestos o baja gastos hasta salir de la deuda.");
                }

                if (lu.roadlessPasses >= 5)
                {
                    return new Diagnosis(Sev.Crit, "Sin calle", "Sin acceso a calle.", "Conecta el lote a una calle.");
                }

                return lu.floodChecks >= 5
                    ? new Diagnosis(Sev.Crit, "Inundado", "El edificio está inundado.", "Protege o mueve el edificio.")
                    : new Diagnosis(Sev.Crit, "Apagado", "Apagado en el inspector.", "Enciéndelo con el botón de energía del inspector.");
            }

            if (b.cat.utility)
            {
                return new Diagnosis(Sev.Ok, "Funciona bien", "", "");
            }

            if (b.jobs > 0f && b.workers <= 0f)
            {
                return new Diagnosis(Sev.Crit, "Sin trabajadores", "0 de " + Mathf.RoundToInt(b.jobs) + " puestos cubiertos.", "Falta desempleo cerca: zonifica más vivienda o mejora el transporte.");
            }

            if (b.usage > 1.05f)
            {
                string fix = lu.data.floorsReal < EstateUtils.ServiceMaxFloors(lu.data.service)
                    ? "Usa AMPLIAR en el inspector o construye otro cerca."
                    : "Ya está al máximo: construye otro cerca.";
                if (b.funding < 100f)
                {
                    fix += " Sube la financiación (ahora " + Mathf.RoundToInt(b.funding) + " %).";
                }

                return new Diagnosis(Sev.Crit, "Sobre capacidad",
                    Mathf.RoundToInt(b.users) + " usuarios para " + Mathf.RoundToInt(b.capacity) + " plazas.", fix);
            }

            if (b.usage >= 0.95f)
            {
                return new Diagnosis(Sev.Warn, "Casi lleno", Mathf.RoundToInt(b.users) + " de " + Mathf.RoundToInt(b.capacity) + " plazas.", "Planifica una ampliación o un edificio nuevo.");
            }

            return b.jobs > 0f && b.workers < b.jobs * 0.8f
                ? new Diagnosis(Sev.Warn, "Faltan trabajadores", Mathf.RoundToInt(b.workers) + " de " + Mathf.RoundToInt(b.jobs) + " puestos.", "Zonifica más vivienda cerca.")
                : new Diagnosis(Sev.Ok, "Funciona bien", "", "");
        }

        private void BuildProblems()
        {
            Dictionary<string, ProblemGroup> map = new();
            foreach (Building b in buildings)
            {
                if (b.dx.sev is not Sev.Warn and not Sev.Crit)
                {
                    continue;
                }

                string key = b.cat.key + "|" + b.dx.title;
                if (!map.TryGetValue(key, out ProblemGroup g))
                {
                    g = new ProblemGroup { cat = b.cat, key = key, title = b.dx.title, cause = b.dx.cause, fix = b.dx.fix, sev = b.dx.sev };
                    map.Add(key, g);
                    problems.Add(g);
                }
                g.items.Add(b);
                if (b.dx.sev == Sev.Crit)
                {
                    g.sev = Sev.Crit;
                }
            }
            foreach (ProblemGroup g in problems)
            {
                int n = g.items.Count;
                g.title = n + " de " + g.cat.name + ": " + g.title.ToLower();
                if (g.key.EndsWith("|Sobre capacidad"))
                {
                    // Sum for the whole group, not the first building's numbers
                    float users = 0f, cap = 0f;
                    foreach (Building b in g.items)
                    {
                        if (b.open) { users += b.users; cap += b.capacity; }
                    }

                    if (cap > 0f)
                    {
                        g.cause = Mathf.RoundToInt(users) + " usuarios para " + Mathf.RoundToInt(cap) + " plazas (" + Mathf.RoundToInt(users / cap * 100f) + " %).";
                    }
                }
                else if (n > 1)
                {
                    g.cause += " Afecta a " + n + " edificios.";
                }
            }

            // City-wide utility networks: one problem per network that is near or over its limit.
            foreach (Category c in categories)
            {
                if (!c.utility || c.networkLoad < 0.95f)
                {
                    continue;
                }

                bool over = c.networkLoad > 1.05f;
                ProblemGroup g = new()
                {
                    cat = c,
                    key = c.key + "|net",
                    sev = over ? Sev.Crit : Sev.Warn,
                    title = NetworkName(c.key) + " al " + Mathf.RoundToInt(c.networkLoad * 100f) + " %",
                    cause = over ? "La demanda supera la oferta. Los edificios de la red pierden servicio." : "La red está casi al límite.",
                    fix = c.key == "pow" ? "Construye otra central eléctrica o baja el consumo."
                        : c.key == "wat" ? "Construye otra bomba de agua."
                        : "Construye otro vertedero o centro de reciclaje."
                };
                foreach (Building b in c.items)
                {
                    if (b.open)
                    {
                        g.items.Add(b);
                    }
                }

                problems.Add(g);
            }

            problems.Sort((a, b) =>
            {
                int s = b.sev.CompareTo(a.sev);
                return s != 0 ? s : b.items.Count.CompareTo(a.items.Count);
            });
        }

        // Maps a game lot to one of the eight categories. Unknown types go by their estate type.
        private Category CategoryOf(LotUnit lu)
        {
            switch (lu.serviceType)
            {
                case ServiceType.Elementary:
                case ServiceType.HighSchool:
                case ServiceType.University: return categories[Edu];
                case ServiceType.Hospital: return categories[Health];
                case ServiceType.Police:
                case ServiceType.Prison:
                case ServiceType.Fire: return categories[Sec];
                case ServiceType.Gas: return categories[Pow];
                case ServiceType.Pump: return categories[Wat];
                case ServiceType.Landfill:
                case ServiceType.Recycling: return categories[Was];
                case ServiceType.Park: return categories[Park];
                case ServiceType.Depot: return categories[Trans];
            }
            return lu.estate switch
            {
                EstateType.EDU => categories[Edu],
                EstateType.HOS => categories[Health],
                EstateType.POL or EstateType.FIR => categories[Sec],
                EstateType.POW => categories[Pow],
                EstateType.WAT => categories[Wat],
                EstateType.WAS => categories[Was],
                EstateType.LEI => categories[Park],
                EstateType.TRA => categories[Trans],
                _ => null,
            };
        }

        private static string DisplayName(LotUnit lu)
        {
            string key = EstateUtils.GetEstateLocKey(lu);
            string text = string.IsNullOrEmpty(key) ? "" : Loc._.Text(key);
            if (string.IsNullOrEmpty(text) || text == key)
            {
                text = lu.serviceType == ServiceType.Park ? "Parque" : lu.serviceType.ToString();
            }

            return text;
        }

        private static Sprite IconFor(string key)
        {
            MainInterface ui = MainInterface._;
            return key switch
            {
                "edu" => ui?.educationIcon,
                "health" => ui?.healthIcon,
                "sec" => ui?.securityIcon,
                "pow" => ui?.powerIcon,
                "wat" => ui?.waterIcon,
                "was" => ui?.wasteIcon,
                "park" => UiSprites.Tree,
                "trans" => Census._?.spriteBus,
                _ => null,
            };
        }
    }
}
