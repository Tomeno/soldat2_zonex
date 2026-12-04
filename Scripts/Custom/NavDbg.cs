using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Teal;
using Newtonsoft.Json;
using System.Linq;

/*
 * Navigation debug script.
 * author: @Tomeno
 * script version: 0.1
 */

namespace ZoneX
{
    [DisallowMultipleComponent]
    public class NavDbg : MonoBehaviour {
        private class PriorityQueue<T> {
            private List<KeyValuePair<T, float>> elements = new List<KeyValuePair<T, float>>();

            public int Count {
                get { return elements.Count; }
            }

            public void Enqueue(T item, float priority) {
                elements.Add(new KeyValuePair<T, float>(item, priority));
            }

            public T Dequeue() {
                int bestIndex = 0;

                for (int i = 0; i < elements.Count; i++) {
                    if (elements[i].Value < elements[bestIndex].Value) {
                        bestIndex = i;
                    }
                }

                T bestItem = elements[bestIndex].Key;
                elements.RemoveAt(bestIndex);
                return bestItem;
            }

            public bool Contains(T item) {
                return elements.Exists(x => x.Key.Equals(item));
            }
        }
        public class NavX {
            static readonly float sqrt2 = (float)Math.Sqrt(2);
            [Flags]
            public enum Dirs {
                Zero = 0,
                Up = 1 << 0,
                Right = 1 << 1,
                Down = 1 << 2,
                Left = 1 << 3,
                UpRight = 1 << 4,
                DownRight = 1 << 5,
                DownLeft = 1 << 6,
                UpLeft = 1 << 7
            }

            public static Vector2 DirToVec(Dirs dir)
            {
                switch (dir)
                {
                    case Dirs.Up:
                        return Vector2.up;
                    case Dirs.Right:
                        return Vector2.right;
                    case Dirs.Down:
                        return Vector2.down;
                    case Dirs.Left:
                        return Vector2.left;
                    case Dirs.UpRight:
                        return Vector2.up + Vector2.right;
                    case Dirs.DownRight:
                        return Vector2.down + Vector2.right;
                    case Dirs.DownLeft:
                        return Vector2.down + Vector2.left;
                    case Dirs.UpLeft:
                        return Vector2.up + Vector2.left;
                    case Dirs.Zero:
                    default:
                        return Vector2.zero;
                }
            }

            public static (int, int) DirToXY(Dirs dir)
            {
                switch (dir)
                {
                    case Dirs.Up:
                        return (0, 1);
                    case Dirs.Right:
                        return (1, 0);
                    case Dirs.Down:
                        return (0, -1);
                    case Dirs.Left:
                        return (-1, 0);
                    case Dirs.UpRight:
                        return (1, 1);
                    case Dirs.DownRight:
                        return (1, -1);
                    case Dirs.DownLeft:
                        return (-1, -1);
                    case Dirs.UpLeft:
                        return (-1, 1);
                    case Dirs.Zero:
                    default:
                        return (0, 0);
                }
            }
            
            public static float DirToDist(Dirs dir)
            {
                switch (dir)
                {
                    case Dirs.Up:
                    case Dirs.Right:
                    case Dirs.Down:
                    case Dirs.Left:
                        return 1f;
                    case Dirs.UpRight:
                    case Dirs.DownRight:
                    case Dirs.DownLeft:
                    case Dirs.UpLeft:
                        return sqrt2;
                    case Dirs.Zero:
                    default:
                        return float.PositiveInfinity;
                }
            }
            
            public static Dirs XYToDir(int x, int y)
            {
                if (x == 0)
                {
                    if (y > 0)
                        return Dirs.Up;
                    return Dirs.Down;
                }
                if (x > 0)
                {
                    if (y > 0)
                        return Dirs.UpRight;
                    else if (y == 0)
                        return Dirs.Right;
                    return Dirs.DownRight;
                }
                if (y > 0)
                    return Dirs.UpLeft;
                else if (y == 0)
                    return Dirs.Left;
                return Dirs.DownLeft;
            }
            public class NavPoint {
                public int xi;
                public int yi;
                public Vector2 pos;
                public Dirs dirs;
                public List<(NavPoint, float)> neighbors;

                public NavPoint(int x, int y, Vector2 newPos) {
                    xi = x;
                    yi = y;
                    pos = newPos;
                    dirs = Dirs.Zero;
                }
            }
            public static bool Ready = false;
            public static int PointsX = -1;
            public static int PointsY = -1;
            public static float PointTargetScale = 2.0f;

            private static float Heuristic(NavPoint a, NavPoint b)
            {
                return Vector2.Distance(a.pos, b.pos);
            }
            public static NavPoint[,] NavPoints = null;

            public static LayerMask PathMask;
            
            
            static List<NavPoint> GetNeigbors(NavPoint start) {
                var res = new List<NavPoint>();
                int x = start.xi;
                int y = start.yi;
                foreach (Dirs value in Enum.GetValues(typeof(Dirs)))
                {
                    if (start.dirs.HasFlag(value))
                    {
                        var (xs, ys) = DirToXY(value);
                        NavPoint neighbor = GetPoint(x + xs, y + ys);
                        if (neighbor != null)
                        {
                            res.Add(neighbor);
                        }
                    }
                }

                return res;
            }
            
            static List<(NavPoint, float)> GetNeigborsDist(NavPoint start) {
                var res = new List<(NavPoint, float)>();
                int x = start.xi;
                int y = start.yi;
                foreach (Dirs value in Enum.GetValues(typeof(Dirs)))
                {
                    if (start.dirs.HasFlag(value))
                    {
                        var (xs, ys) = DirToXY(value);
                        NavPoint neighbor = GetPoint(x + xs, y + ys);
                        if (neighbor != null)
                        {
                            res.Add((neighbor, DirToDist(value)));
                        }
                    }
                }

                return res;
            }

            public static Vector2 PointsCoordPos(int x, int y)
            {
                Map map = Map.Get;
                Bounds bounds = map.bounds;
                return (Vector2)bounds.min + new Vector2(x * PointTargetScale, y * PointTargetScale);
            }
            
            public static NavPoint GetPoint(int x, int y)
            {
                if (x < 0 || y < 0 || x >= PointsX || y >= PointsY)
                    return null;
                return NavPoints[x, y];
            }

            public static NavPoint GetNearestPoint(Vector2 vec)
            {
                NavPoint result = null;
                float bestDistance = float.PositiveInfinity;
                int px = Math.Min((int)Math.Floor(vec.x / PointTargetScale), PointsX-1);
                int py = Math.Min((int)Math.Floor(vec.y / PointTargetScale), PointsY-1);
                for (int xs = 0; xs <= 1; xs++)
                {
                    for (int ys = 0; ys <= 1; ys++)
                    {
                        NavPoint cur = GetPoint(px + xs, py + ys);
                        if (cur != null)
                        {
                            Vector2 delta = cur.pos - vec;
                            float curDistance = delta.sqrMagnitude;
                            if (curDistance > bestDistance)
                                continue;
                            
                            result = cur;
                            bestDistance = curDistance;
                        }
                    }
                }

                if (result != null) return result;
                
                // TODO: replace with smarter expansion algorithm
                for (int x = 0; x < NavPoints.GetLength(0); x++)
                {
                    for (int y = 0; y < NavPoints.GetLength(1); y++)
                    {
                        NavPoint cur = GetPoint(x, y);
                        if (cur != null)
                        {
                            Vector2 delta = cur.pos - vec;
                            float curDistance = delta.sqrMagnitude;
                            if (curDistance > bestDistance)
                                continue;
                        
                            result = cur;
                            bestDistance = curDistance;
                        }
                    }
                }
                return result;
            }

            public static NavPoint GetNearestVisiblePoint(Vector2 vec)
            {
                NavPoint result = null;
                float bestDistance = float.PositiveInfinity;
                int px = Math.Min((int)Math.Floor(vec.x / PointTargetScale), PointsX-1);
                int py = Math.Min((int)Math.Floor(vec.y / PointTargetScale), PointsY-1);
                var rayResults = new RaycastHit2D[1];
                for (int xs = 0; xs <= 1; xs++)
                {
                    for (int ys = 0; ys <= 1; ys++)
                    {
                        NavPoint cur = GetPoint(px + xs, py + ys);
                        if (cur != null)
                        {
                            Vector2 delta = cur.pos - vec;
                            float curDistance = delta.sqrMagnitude;
                            if (curDistance > bestDistance)
                                continue;
                            
                            int hits = Physics2D.RaycastNonAlloc(cur.pos, -delta, rayResults, delta.magnitude, PathMask);
                            if (hits > 0)
                                continue;
                            
                            result = cur;
                            bestDistance = curDistance;
                        }
                    }
                }

                // if this fails, we're screwed anyway, just get the nearest one. i'm not tracing allat
                return result ?? GetNearestPoint(vec);
            }

            public static bool CheckHits(int inHits, RaycastHit2D[] rayResults)
            {
                for (int i = 0; i < inHits; i++)
                {
                    var collision = rayResults[i];
                    ProtoshapeEdit pe = collision.collider.GetComponent<ProtoshapeEdit>();
                    if (pe)
                    {
                        var shapeType = pe.mapData.type;
                        if (shapeType == ProtoshapeEdit.ColliderType.Solid ||
                            shapeType == ProtoshapeEdit.ColliderType.PlayersCollide ||
                            shapeType == ProtoshapeEdit.ColliderType.Deadly)
                        {
                            return false;
                        }
                    }
                }
                return true;
            }
            public static void InitializeGlobal() {
                Map map = Map.Get;
                Bounds bounds = map.bounds;
                float mapW = bounds.size.x;
                float mapH = bounds.size.y;
                PathMask = LayerMask.GetMask(new string[]{"Gostek","Ground"});
                PointsX = (int)(mapW / PointTargetScale);
                PointsY = (int)(mapH / PointTargetScale);
                
                var colliderResults = new Collider2D[32];
                var rayResults = new RaycastHit2D[32];
                
                NavPoints = new NavPoint[PointsX, PointsY];
                // Create NavPoints
                for (int x = 0; x < PointsX; x++) {
                    for (int y = 0; y < PointsY; y++)
                    {
                        Vector2 targetPoint = PointsCoordPos(x, y);
                        int hits = Physics2D.OverlapPointNonAlloc(targetPoint, colliderResults, PathMask);
                        if (hits == 0)
                        {
                            NavPoints[x, y] = new NavPoint(x, y, targetPoint);
                        }
                        // Maybe TODO: if we're near the edge of a wall, try to nudge the point out of it if possible
                    }
                }
                
                // Create NavPoint neighbor links
                for (int x = 0; x < PointsX; x++) {
                    for (int y = 0; y < PointsY; y++)
                    {
                        NavPoint point = NavPoints[x, y];
                        if (point == null)
                            continue;
                        // Manually unrolled neighbor traces
                        { // Right
                            NavPoint neigbor = GetPoint(x + 1, y);
                            if (neigbor != null)
                            {
                                Vector2 delta = neigbor.pos - point.pos;
                                int hits = Physics2D.RaycastNonAlloc(point.pos, delta.normalized, rayResults, delta.magnitude);
                                if (CheckHits(hits, rayResults))
                                {
                                    point.dirs |= Dirs.Right;
                                    neigbor.dirs |= Dirs.Left;
                                }
                            }
                        }
                        { // UpRight
                            NavPoint neigbor = GetPoint(x + 1, y + 1);
                            if (neigbor != null)
                            {
                                Vector2 delta = neigbor.pos - point.pos;
                                int hits = Physics2D.RaycastNonAlloc(point.pos, delta.normalized, rayResults, delta.magnitude);
                                if (CheckHits(hits, rayResults))
                                {
                                    point.dirs |= Dirs.UpRight;
                                    neigbor.dirs |= Dirs.DownLeft;
                                }
                            }
                        }
                        { // Up
                            NavPoint neigbor = GetPoint(x, y + 1);
                            if (neigbor != null)
                            {
                                Vector2 delta = neigbor.pos - point.pos;
                                int hits = Physics2D.RaycastNonAlloc(point.pos, delta.normalized, rayResults, delta.magnitude);
                                if (CheckHits(hits, rayResults))
                                {
                                    point.dirs |= Dirs.Up;
                                    neigbor.dirs |= Dirs.Down;
                                }
                            }
                        }
                        { // UpLeft
                            NavPoint neigbor = GetPoint(x - 1, y + 1);
                            if (neigbor != null)
                            {
                                Vector2 delta = neigbor.pos - point.pos;
                                int hits = Physics2D.RaycastNonAlloc(point.pos, delta.normalized, rayResults, delta.magnitude);
                                if (CheckHits(hits, rayResults))
                                {
                                    point.dirs |= Dirs.UpLeft;
                                    neigbor.dirs |= Dirs.DownRight;
                                }
                            }
                        }
                    }
                }

                // Remove points with 0 neighbors
                for (int x = 0; x < PointsX; x++)
                {
                    for (int y = 0; y < PointsY; y++)
                    {
                        NavPoint point = NavPoints[x, y];
                        if (point != null)
                        {
                            if (point.dirs == Dirs.Zero)
                                NavPoints[x, y] = null;
                            else
                                point.neighbors = GetNeigborsDist(point);
                        }
                    }
                }

                Ready = true;
            }

            public static void ResetGlobal()
            { 
                Ready = false;
                PointsX = -1;
                PointsY = -1; 
                //PointTargetScale = 10f;
                NavPoints = null;
            }

            public static List<NavPoint> AStar(NavPoint start, NavPoint goal)
            {
                var cameFrom = new Dictionary<NavPoint, NavPoint>();
                var gScore = new Dictionary<NavPoint, float> { [start] = 0 };
                var fScore = new Dictionary<NavPoint, float> { [start] = Heuristic(start, goal) };
                PriorityQueue<NavPoint> openSet = new PriorityQueue<NavPoint>();
                openSet.Enqueue(start, fScore[start]);
                
                Debug.Log("Path start");
                while (openSet.Count > 0)
                {
                    var current = openSet.Dequeue();
                    if (current == goal)
                    {
                        return ReconstructPath(cameFrom, current);
                    }
                    foreach (var (neighbor, dist) in current.neighbors)
                    {
                        var tentativeGScore = gScore[current] + dist;
                        if (!gScore.ContainsKey(neighbor) || tentativeGScore < gScore[neighbor])
                        {
                            cameFrom[neighbor] = current;
                            gScore[neighbor] = tentativeGScore;
                            fScore[neighbor] = gScore[neighbor] + Heuristic(neighbor, goal);
                            if (!openSet.Contains(neighbor))
                            {
                                openSet.Enqueue(neighbor, fScore[neighbor]);
                            }
                        }
                    }
                }

                return null; // No path found
            }

            private static List<NavPoint> ReconstructPath(Dictionary<NavPoint, NavPoint> cameFrom, NavPoint current)
            {
                var totalPath = new List<NavPoint> { current };
                while (cameFrom.ContainsKey(current))
                {
                    current = cameFrom[current];
                    totalPath.Insert(0, current);
                }
                return totalPath;
            }
        }

        private void Awake () {
            Debug.Log("NavX Init Start");
            NavX.InitializeGlobal();
            Debug.Log("NavX Init End");
        }

        public Vector2 W2S(Vector3 inVec) {
            Vector2 outVec = GameCamera.Get.cam.WorldToScreenPoint(inVec);
            outVec.y = Screen.height - outVec.y;
            return outVec;
        }

        public void DrawIndicator(Vector3 world, string text)
        {
            Vector2 sp = W2S(world);
            if (sp.x > 0 && sp.y > 0 && sp.x < Screen.width && sp.y < Screen.height)
                GUI.Label(new Rect(sp.x - 5, sp.y - 10, 100, 28), text);
        }
        

        public void DrawDot(Vector3 world)
        {
            Vector2 sp = W2S(world);
            if (sp.x > 0 && sp.y > 0 && sp.x < Screen.width && sp.y < Screen.height)
                GUI.Label(new Rect(sp.x - 3, sp.y - 22, 100, 28), ".");
        }

        public void DrawLine(Vector2 start, Vector2 end, int count = 20)
        {
            Vector2 delta = end - start;
            float len = delta.magnitude;
            if (count > len / 10f)
                count = (int)(len / 10f);
		
            float step = 1f / count;
		
            for (float lerp = 0f; lerp < 1f; lerp += step) {
                Vector2 lerpS = Vector2.Lerp(start, end, lerp);
                if (lerpS.x > 0 && lerpS.y > 0 && lerpS.x < Screen.width && lerpS.y < Screen.height)
                    GUI.Label(new Rect(lerpS.x - 3, lerpS.y - 22, 100, 28), ".");
            }
        }
        
        private void OnGUI()
        {
            int line = 0;
            try
            {
                Player local = Players.Get.GetLocalPlayer();
                if (local is null)
                    return;
                var controls = local.controlled;
                if (controls is null)
                    return;
                var localPos = controls.transform.position;
                var mouseWorld = controls.GetAimWorld();
                line = 2;

                GUI.skin.label.fontSize = 22;
                GUI.skin.label.normal.textColor = new Color(1f, 0f, 0f, 1f);
                NavX.NavPoint localNearest = NavX.GetNearestVisiblePoint(localPos);
                DrawDot(localNearest.pos);
                line = 3;

                GUI.skin.label.normal.textColor = new Color(1f, 0f, 1f, 1f);

                DrawDot(mouseWorld);
                NavX.NavPoint mouseNearest = NavX.GetNearestVisiblePoint(mouseWorld);
                line = 4;

                GUI.skin.label.normal.textColor = new Color(0f, 1f, 1f, 1f);
                DrawDot(mouseNearest.pos);

                GUI.skin.label.normal.textColor = new Color(1f, 1f, 1f, 0.5f);
                line = 5;

                var delta = mouseWorld - (Vector2)localPos;
                var rayResults = new RaycastHit2D[32];
                int hits = Physics2D.RaycastNonAlloc(localPos, delta.normalized, rayResults, delta.magnitude);
                DrawLine(W2S(localPos), W2S(mouseWorld));
                GUI.Label(new Rect(100, 40, 500, 500), "Hits: " + hits);
                GUI.Label(new Rect(100, 70, 500, 500), "Origin: " + localPos);
                if (hits > 0)
                {
                    GUI.Label(new Rect(100, 100, 500, 500), "HitPoint: " + rayResults[0].point);
                }
                else
                {
                    GUI.Label(new Rect(100, 100, 500, 500), "HitPoint: " + mouseWorld);
                }
                /*if (hits == 0)
                {
                    GUI.skin.label.normal.textColor = new Color(0f, 1f, 0f, 1f);
                    DrawLine(W2S(localPos), W2S(mouseWorld));
                }
                else
                {
                    var hit = rayResults[0];
                    if (NavX.CheckHits(hits, rayResults))
                    {
                        GUI.skin.label.normal.textColor = new Color(1f, 1f, 0f, 1f);
                    }
                    else
                    {
                        GUI.skin.label.normal.textColor = new Color(1f, 0f, 0f, 1f);
                    }
                    DrawLine(W2S(localPos), W2S(hit.point));
                }*/
                
                if (false && NavX.Ready)
                {
                    line = 6;
                    /*for (int x = 0; x < NavX.NavPoints.GetLength(0); x++)
                    {
                        for (int y = 0; y < NavX.NavPoints.GetLength(1); y++)
                        {
                            NavX.NavPoint point = NavX.NavPoints[x, y];
                            if (point != null)
                            {
                                DrawDot(point.pos);
                            }
                        }
                    }*/

                    line = 7;

                    
                    if (localNearest != null && mouseNearest != null)
                    {
                        var path = NavX.AStar(localNearest, mouseNearest);
                        line = 8;
                        if (path != null && path.Count > 0)
                        {
                            var lastPos = localNearest.pos;
                            foreach (var pt in path)
                            {
                                GUI.skin.label.normal.textColor = new Color(0f, 1f, 0f, 1f);
                                DrawDot(pt.pos);
                                GUI.skin.label.normal.textColor = new Color(0f, 1f, 0f, 0.5f);
                                DrawDot((lastPos + pt.pos) / 2);
                                lastPos = pt.pos;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.Log("[NavDbg:OnGUI] Caught exception " + ex.GetType() + " with line " + line);
            }
        }

        private void OnDestroy () {
            Debug.Log("NavX Destroy Start");
            NavX.ResetGlobal();
            Debug.Log("NavX Destroy End");
        }
    }
}
