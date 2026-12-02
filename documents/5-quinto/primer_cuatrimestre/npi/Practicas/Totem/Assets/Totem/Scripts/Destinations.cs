using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Totem
{
    /// <summary>Un sitio al que se puede pedir ruta en el tótem.</summary>
    public class Destination
    {
        public enum Kinds { Classroom, Place, Cafeteria, Canteen }

        public string Label;      // «Aula 2.2», «Cafetería»…
        public Kinds Kind;
        public string Room;       // «2.2» (solo aulas)
        public string NodeId;     // nodo del grafo, si la demo tiene ruta hasta él
        public string Keywords;   // palabras extra para la búsqueda

        public static Destination ForRoom(string room)
        {
            return new Destination { Label = "Aula " + room, Kind = Kinds.Classroom, Room = room };
        }
    }

    /// <summary>
    /// Catálogo de destinos: las aulas que aparecen en el horario y los lugares de interés del
    /// edificio. La demo solo tiene ruta guiada completa hasta el aula 2.2; para el resto el mapa
    /// enseña el edificio y lo avisa.
    /// </summary>
    public static class Destinations
    {
        private static List<Destination> all;

        public static readonly string[] PlaceNames =
        {
            "Biblioteca", "Secretaría", "Conserjería", "Aseos", "Salón de actos", "Delegación de estudiantes",
        };

        public static List<Destination> All(CampusData data)
        {
            if (all != null) return all;
            all = new List<Destination>();

            // Aulas: las del horario y la 0.5 (que también está en la app), ordenadas.
            var rooms = new SortedDictionary<string, bool>();
            rooms["0.5"] = true;
            if (data != null && data.Timetable != null && data.Timetable.semesters != null)
                foreach (SemesterInfo s in data.Timetable.semesters)
                    if (s.classes != null)
                        foreach (ClassInfo c in s.classes)
                            if (!string.IsNullOrEmpty(c.room)) rooms[c.room] = true;
            foreach (string room in rooms.Keys) all.Add(Destination.ForRoom(room));

            all.Add(new Destination { Label = "Cafetería", Kind = Destination.Kinds.Cafeteria, Keywords = "cafe bar desayuno" });
            all.Add(new Destination { Label = "Comedor", Kind = Destination.Kinds.Canteen, Keywords = "comida menu almuerzo" });
            foreach (string name in PlaceNames)
                all.Add(new Destination { Label = name, Kind = Destination.Kinds.Place });
            return all;
        }

        public static List<Destination> Classrooms(CampusData data)
        {
            return All(data).FindAll(d => d.Kind == Destination.Kinds.Classroom);
        }

        public static List<Destination> Places(CampusData data)
        {
            return All(data).FindAll(d => d.Kind == Destination.Kinds.Place);
        }

        public static Destination First(CampusData data, Destination.Kinds kind)
        {
            return All(data).Find(d => d.Kind == kind);
        }

        /// <summary>Destinos cuyo nombre (o palabras clave) contiene lo escrito, sin tildes ni mayúsculas.</summary>
        public static List<Destination> Search(CampusData data, string typed, int max)
        {
            var result = new List<Destination>();
            string q = Normalize(typed);
            if (q.Length == 0) return result;
            // Primero lo que empieza por lo escrito, luego lo que lo contiene.
            foreach (Destination d in All(data))
                if (result.Count < max && Normalize(d.Label).StartsWith(q)) result.Add(d);
            foreach (Destination d in All(data))
            {
                if (result.Count >= max) break;
                if (result.Contains(d)) continue;
                if (Normalize(d.Label + " " + d.Keywords).Contains(q)) result.Add(d);
            }
            return result;
        }

        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            // La Ñ se aparta antes de quitar tildes (si no, quedaría en N) y se devuelve al final.
            string decomposed = s.ToUpperInvariant().Replace('Ñ', '\u0001').Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c);
            }
            return sb.ToString().Replace('\u0001', 'Ñ').Trim();
        }
    }
}
