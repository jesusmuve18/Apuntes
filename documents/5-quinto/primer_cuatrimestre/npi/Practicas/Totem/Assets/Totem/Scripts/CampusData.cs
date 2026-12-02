using System;
using System.Collections.Generic;
using UnityEngine;

namespace Totem
{
    // Mismos ficheros que usa la app Android (indoor/graph.json y schedule/timetable.json),
    // copiados en Assets/Resources/Totem. JsonUtility ignora los campos que no se declaran aquí.

    [Serializable]
    public class GraphFile
    {
        public BuildingInfo building;
        public List<FloorInfo> floors = new List<FloorInfo>();
        public List<NodeInfo> nodes = new List<NodeInfo>();
        public List<EdgeInfo> edges = new List<EdgeInfo>();
        public List<RouteInfo> routes = new List<RouteInfo>();
    }

    [Serializable]
    public class EdgeInfo
    {
        public string from;
        public string to;
        public string kind;
    }

    [Serializable]
    public class BuildingInfo
    {
        public string nameEs;
        public string entranceNodeId;
        public string defaultDestinationNodeId;
        public float planAspectRatio = 1.3333f;
    }

    [Serializable]
    public class FloorInfo
    {
        public string id;
        public string nameEs;
        public string planAsset;
        public int level;
    }

    [Serializable]
    public class NodeInfo
    {
        public string id;
        public string floorId;
        public string nameEs;
        public string descriptionEs;
        public float planX;
        public float planY;
    }

    [Serializable]
    public class RouteInfo
    {
        public string id;
        public bool accessible;
        public List<RouteStop> stops = new List<RouteStop>();
    }

    [Serializable]
    public class RouteStop
    {
        public string nodeId;
    }

    [Serializable]
    public class TimetableFile
    {
        public string groupEs;
        public List<string> subgroups = new List<string>();
        public List<SemesterInfo> semesters = new List<SemesterInfo>();
    }

    [Serializable]
    public class SemesterInfo
    {
        public string id;
        public List<SubjectInfo> subjects = new List<SubjectInfo>();
        public List<ClassInfo> classes = new List<ClassInfo>();
    }

    [Serializable]
    public class SubjectInfo
    {
        public string code;
        public string nameEs;
    }

    [Serializable]
    public class ClassInfo
    {
        public int day;
        public string start;
        public string end;
        public string subject;
        public string room;
        public string subgroup;
    }

    /// <summary>Datos del campus cargados una vez al arrancar.</summary>
    public class CampusData
    {
        public GraphFile Graph { get; private set; }
        public TimetableFile Timetable { get; private set; }
        public Dictionary<string, Texture2D> Plans { get; private set; }

        public static CampusData Load()
        {
            var data = new CampusData();
            data.Graph = LoadJson<GraphFile>("Totem/graph") ?? new GraphFile();
            data.Timetable = LoadJson<TimetableFile>("Totem/timetable") ?? new TimetableFile();
            data.Plans = new Dictionary<string, Texture2D>();
            foreach (FloorInfo floor in data.Graph.floors)
            {
                // "indoor/plans/planta_baja.jpg" -> "Totem/plans/planta_baja"
                string file = System.IO.Path.GetFileNameWithoutExtension(floor.planAsset ?? "");
                Texture2D tex = Resources.Load<Texture2D>("Totem/plans/" + file);
                if (tex != null) data.Plans[floor.id] = tex;
                else Debug.LogWarning("[Totem] No se encontró el plano " + file);
            }
            return data;
        }

        private static T LoadJson<T>(string path) where T : class
        {
            TextAsset asset = Resources.Load<TextAsset>(path);
            if (asset == null)
            {
                Debug.LogError("[Totem] Falta Resources/" + path + ".json");
                return null;
            }
            return JsonUtility.FromJson<T>(asset.text);
        }

        public NodeInfo Node(string id)
        {
            return Graph.nodes.Find(n => n.id == id);
        }

        public FloorInfo Floor(string id)
        {
            return Graph.floors.Find(f => f.id == id);
        }

        public string SubjectName(SemesterInfo semester, string code)
        {
            SubjectInfo s = semester.subjects.Find(x => x.code == code);
            return s != null ? s.nameEs : code;
        }

        /// <summary>Nodo del grafo de un aula del horario ("2.2" -> "aula_2_2"), o null si no hay ruta.</summary>
        public NodeInfo NodeForRoom(string room)
        {
            if (string.IsNullOrEmpty(room)) return null;
            return Node("aula_" + room.Replace('.', '_'));
        }

        /// <summary>Tipo de arista entre dos nodos del grafo ("WALK", "STAIRS" o "ELEVATOR").</summary>
        public string EdgeKind(string fromId, string toId)
        {
            if (Graph == null || Graph.edges == null) return "WALK";
            foreach (EdgeInfo e in Graph.edges)
            {
                if ((e.from == fromId && e.to == toId) || (e.from == toId && e.to == fromId))
                    return string.IsNullOrEmpty(e.kind) ? "WALK" : e.kind;
            }
            return "WALK";
        }

        /// <summary>Ruta fija hasta un nodo (la de escaleras o la accesible por ascensor).</summary>
        public RouteInfo RouteTo(string destinationId, bool accessible)
        {
            foreach (RouteInfo r in Graph.routes)
            {
                if (r.accessible != accessible || r.stops.Count == 0) continue;
                if (r.stops[r.stops.Count - 1].nodeId == destinationId) return r;
            }
            return null;
        }
    }

    /// <summary>Sesión del usuario identificado en el tótem (o invitado).</summary>
    public class UserSession
    {
        public bool Guest = true;
        public int Year;      // 1..4
        public char Group;    // 'A'..'D'
        public int Subgroup;  // 1..3

        public string Label
        {
            get { return Guest ? "Invitado" : Year + "º " + Group + " · " + Group + Subgroup; }
        }

        public string SubgroupId
        {
            get { return Guest ? null : Group.ToString() + Subgroup; }
        }

        /// <summary>Código de 3 cifras (1-4) que enseña la app: curso, grupo (1=A…4=D) y subgrupo (1-3).</summary>
        public static UserSession FromCode(int[] digits)
        {
            if (digits == null || digits.Length != 3) return null;
            if (digits[0] < 1 || digits[0] > 4) return null;
            if (digits[1] < 1 || digits[1] > 4) return null;
            if (digits[2] < 1 || digits[2] > 3) return null;
            return new UserSession
            {
                Guest = false,
                Year = digits[0],
                Group = (char)('A' + digits[1] - 1),
                Subgroup = digits[2],
            };
        }
    }
}
