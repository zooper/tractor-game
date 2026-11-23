using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        Dictionary<string, object> snowData;
        string SnowTownModel => VILLAGE ? "kvarnby_town" : "paulus_hook_town";
        readonly HashSet<int> rinkBoardCells=new();
        readonly List<Vector4> rinkBoards = new List<Vector4>(), depotWalls = new List<Vector4>();
        readonly List<Vector3> townObstacles = new List<Vector3>(); // x, z, radius
        readonly List<DepotDoor> depotDoors = new List<DepotDoor>();
        Transform depotRoof, millWheel;
        Bounds roofBounds;
        const float DoorHeight = 4.8f, DoorWidth = 6.8f, DoorBend = .55f;
        class DepotDoor
        {
            public float x, z, travel, hold;
            public readonly Transform[] panels = new Transform[10];
        }

        internal bool TestDepotAndBoards()
        {
            Debug.Log($"Winter depot: {depotDoors.Count} doors; travel {string.Join(", ", depotDoors.ConvertAll(d => d.travel.ToString("F2")))}");
            return depotDoors.Count == 4 && depotDoors[1].travel >= 4.35f && depotDoors[0].travel < 1 &&
                CrossesRinkBoard(91, 82, 89, 82) && !CrossesRinkBoard(91, 75, 89, 75);
        }

        void VillageGround()
        {
            var rink = Json.O(Json.Get(snowData, "rink"));
            float x = Json.F(Json.Get(rink, "x")), z = Json.F(Json.Get(rink, "z"));
            float w = Json.F(Json.Get(rink, "w")) / 2, d = Json.F(Json.Get(rink, "d")) / 2;
            float g0 = Json.F(Json.Get(rink, "gate0")), g1 = Json.F(Json.Get(rink, "gate1"));
            rinkBoards.AddRange(new[] {
                new Vector4(x-w,z-d,x+w,z-d), new Vector4(x-w,z+d,x+w,z+d), new Vector4(x-w,z-d,x-w,z+d),
                new Vector4(x+w,z-d,x+w,g0), new Vector4(x+w,g1,x+w,z+d)
            });
            for (int j = Mathf.Max(0, Mathf.FloorToInt((z-d-1+HALF)/CS)); j <= Mathf.Min(N, Mathf.CeilToInt((z+d+1+HALF)/CS)); j++)
                for (int i = Mathf.Max(0, Mathf.FloorToInt((x-w-1+HALF)/CS)); i <= Mathf.Min(N, Mathf.CeilToInt((x+w+1+HALF)/CS)); i++)
                {
                    int k = idx(i, j); float px = wx(i), pz = wz(j);
                    if (Mathf.Abs(px-x) <= w && Mathf.Abs(pz-z) <= d) markS[k] = 7;
                    foreach (var b in rinkBoards)
                        if (distSeg(px,pz,b.x,b.y,b.z,b.w) < CS*.60f) { kind[k] = 7; rinkBoardCells.Add(k); if(markS[k]!=7) markS[k] = 9; break; }
                }
        }

        void SetupTown(Transform town)
        {
            town.SetParent(world, false);
            Debug.Log($"Winter town: {town.GetComponentsInChildren<MeshRenderer>().Length} mesh batches");
            if (!VILLAGE) return;
            foreach (var obj in Json.A(Json.Get(snowData, "props")))
            {
                var p = Json.O(obj);
                float r = Json.F(Json.Get(p, "r"));
                if (r > 0) townObstacles.Add(new Vector3(Json.F(Json.Get(p,"x")), Json.F(Json.Get(p,"z")), r));
            }
            foreach (var obj in Json.A(Json.Get(snowData, "trees")))
            {
                var p = Json.O(obj);
                townObstacles.Add(new Vector3(Json.F(Json.Get(p,"x")), Json.F(Json.Get(p,"z")), .25f * Json.F(Json.Get(p,"s"), 1)));
            }
            foreach (var obj in Json.A(Json.Get(snowData, "parked")))
            {
                var p = Json.O(obj);
                bool tall = Json.Get(p, "tall") is bool suv && suv;
                var car = Models.Instance(tall ? "car_suv" : "car_sedan");
                if (!car) continue;
                float x = Json.F(Json.Get(p,"x")), z = Json.F(Json.Get(p,"z")), yaw = Json.F(Json.Get(p,"yaw"));
                car.SetParent(world, false);
                car.SetPositionAndRotation(new Vector3(x, sampleAt(gnd,x,z) + .12f, z), Ry(yaw));
                var paint = new MaterialPropertyBlock();
                paint.SetColor("_BaseColor", Hex((int)Json.F(Json.Get(p,"col"))));
                foreach (var renderer in car.GetComponentsInChildren<Renderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                        if (materials[i] && materials[i].name == "body_paint") renderer.SetPropertyBlock(paint, i);
                }
                for (int s=-1; s<=1; s++) townObstacles.Add(new Vector3(x + s * 1.3f * Mathf.Sin(yaw), z + s * 1.3f * Mathf.Cos(yaw), .90f));
            }
            Transform template = null;
            foreach (var node in town.GetComponentsInChildren<Transform>(true))
            {
                if (node.name == "DepotRoof") depotRoof = node;
                else if (node.name == "DepotDoorPanel") template = node;
                else if (node.name == "MillWheel") millWheel = node;
            }
            if (!depotRoof || !template) return;
            template.gameObject.SetActive(false);
            foreach (var obj in Json.A(Json.Get(snowMap,"buildings")))
            {
                var b = Json.O(obj);
                var mill = Json.O(Json.Get(b, "mill"));
                if (millWheel && mill != null) millWheel.position = new Vector3(Json.F(Json.Get(mill,"x")) + 1, 1.3f, Json.F(Json.Get(mill,"z")));
                if (Json.S(Json.Get(b,"st")) != "depot") continue;
                var p = Json.Floats(Json.Get(b,"p"));
                float west=p[0], east=p[0], north=p[1], south=p[1];
                for (int i=2;i<p.Length;i+=2) { west=Mathf.Min(west,p[i]); east=Mathf.Max(east,p[i]); north=Mathf.Min(north,p[i+1]); south=Mathf.Max(south,p[i+1]); }
                float y = Json.F(Json.Get(b,"h"));
                roofBounds = new Bounds(new Vector3((west+east)/2,y+1.28f,(north+south)/2),new Vector3(east-west+.8f,2.7f,south-north+.8f));
                depotWalls.AddRange(new[] { new Vector4(west,north,east,north), new Vector4(east,north,east,south), new Vector4(west,south,east,south) });
                float pitch=(south-north)/4, pier=pitch-DoorWidth;
                for (int i=0;i<=4;i++) depotWalls.Add(new Vector4(west,Mathf.Max(north,north+i*pitch-pier/2),west,Mathf.Min(south,north+i*pitch+pier/2)));
                for (int i=0;i<4;i++)
                {
                    var door = new DepotDoor { x=west, z=north+(i+.5f)*pitch };
                    depotDoors.Add(door);
                    for (int k=0;k<door.panels.Length;k++)
                    {
                        door.panels[k]=Instantiate(template, world);
                        door.panels[k].gameObject.SetActive(true);
                    }
                    PoseDepotDoor(door);
                }
            }
        }

        void PoseDepotDoor(DepotDoor door)
        {
            for (int i=0;i<door.panels.Length;i++)
            {
                float s=door.travel+(i+.5f)*DoorHeight/door.panels.Length, tail=Mathf.Max(0,s-DoorHeight);
                float a=Mathf.Min(Mathf.PI/2,tail/DoorBend);
                door.panels[i].SetPositionAndRotation(new Vector3(door.x+DoorBend*(1-Mathf.Cos(a))+Mathf.Max(0,tail-DoorBend*Mathf.PI/2), Mathf.Min(s,DoorHeight)+DoorBend*Mathf.Sin(a),door.z),Quaternion.AngleAxis(-a*Mathf.Rad2Deg,Vector3.forward));
            }
        }

        void UpdateDepot(float dt)
        {
            if (millWheel) millWheel.Rotate(Vector3.right, 9 * dt, Space.Self);
            if (depotDoors.Count == 0) return;
            var m=Me();
            foreach (var d in depotDoors)
            {
                bool Occupied(float x,float z) => Mathf.Abs(x-d.x)<7 && Mathf.Abs(z-d.z)<DoorWidth/2+1.1f;
                bool near=m.x>d.x-18 && m.x<d.x+15 && Mathf.Abs(m.z-d.z)<DoorWidth/2+.65f;
                near |= Occupied(loader.x,loader.z) || (saltTruck != null && Occupied(saltTruck.x,saltTruck.z)) || (blower != null && Occupied(blower.x,blower.z));
                d.hold=near?1.8f:Mathf.Max(0,d.hold-dt);
                float next=Mathf.MoveTowards(d.travel,d.hold>0?DoorHeight+DoorBend*Mathf.PI/2:0,dt*(d.hold>0?6:3.4f));
                if (next!=d.travel) { d.travel=next; PoseDepotDoor(d); }
            }
        }

        void UpdateDepotRoof(Vector3 pos, Vector3 target)
        {
            if (!depotRoof) return;
            var to=target-pos;
            bool hide=roofBounds.Contains(pos) || (roofBounds.IntersectRay(new Ray(pos,to.normalized),out float d) && d<to.magnitude);
            if (depotRoof.gameObject.activeSelf == hide) depotRoof.gameObject.SetActive(!hide);
        }

        // Fixed safety envelope, independent of the soft-obstacle escape assist.
        float BoardPenetration(float x,float z,float radius)
        {
            float overlap=0;
            foreach(var b in rinkBoards) overlap=Mathf.Max(overlap,radius+.10f-distSeg(x,z,b.x,b.y,b.z,b.w));
            return overlap;
        }
        bool BoardMotionBlocked(Vector2 from,Vector2 to,float radius)
        {
            if(rinkBoards.Count==0) return false;
            return CrossesRinkBoard(from.x,from.y,to.x,to.y) ||
                BoardPenetration(to.x,to.y,radius)>BoardPenetration(from.x,from.y,radius)+.0001f;
        }
        bool TownObstacle(float x,float z,float r,bool includeRinkBoards=true)
        {
            if (!VILLAGE) return false;
            if(includeRinkBoards) foreach (var b in rinkBoards) if (distSeg(x,z,b.x,b.y,b.z,b.w)<r+.08f) return true;
            foreach (var b in depotWalls) if (distSeg(x,z,b.x,b.y,b.z,b.w)<r+.15f) return true;
            foreach (var b in depotDoors)
                if (b.travel<4.35f && distSeg(x,z,b.x,b.z-DoorWidth/2,b.x,b.z+DoorWidth/2)<r+.10f) return true;
            foreach (var o in townObstacles)
            {
                float dx=x-o.x, dz=z-o.y, rr=r+o.z;
                if (dx*dx+dz*dz<rr*rr) return true;
            }
            return false;
        }

        internal bool CheckRinkSnowBoundary()
        {
            float mass=0, outside=0, inside=0;
            void Sample(out float a,out float b)
            {
                a=b=0;
                for(int j=0;j<=N;j++) for(int i=0;i<=N;i++)
                {
                    float x=wx(i),z=wz(j); if(x<85 || x>95 || z<71 || z>86) continue;
                    float v=(h[idx(i,j)]-hMin[idx(i,j)])*A;
                    if(x<90) a+=v; else b+=v;
                }
            }
            Sample(out inside,out outside);
            pushTo(88,82,92,82,1,-1);
            Sample(out float near,out float far);
            mass=near+far-inside-outside;
            bool wall=Mathf.Abs(mass-1)<.02f && Mathf.Abs(far-outside)<.01f;
            pushTo(88,75,92,75,1,-1);
            Sample(out _,out float gate);
            Debug.Log($"TEST rink boundary: wall deposited {mass:F2} m3, far side {far-outside:F3}, open gate {gate-far:F2}");
            return wall && gate-far>.95f;
        }

        // The authored red cap is centred at 1.22 m and is 0.14 m high.
        const float RinkBoardTop=1.29f;
        bool CrossesRinkBoard(float sx,float sz,float tx,float tz) =>
            RinkBoardCrossing(sx,sz,tx,tz,0,0,float.PositiveInfinity);

        bool RinkBoardCrossing(float sx,float sz,float tx,float tz,float sy,float ty,float maxY)
        {
            if(rinkBoards.Count==0 || (sx<64 && tx<64) || (sx>92 && tx>92) || (sz<70 && tz<70) || (sz>90 && tz>90)) return false;
            foreach (var b in rinkBoards)
            {
                if (b.x==b.z && (sx<b.x)!=(tx<b.x))
                {
                    float t=(b.x-sx)/(tx-sx), q=Mathf.Lerp(sz,tz,t);
                    if (q>=b.y && q<=b.w && Mathf.Lerp(sy,ty,t)<maxY) return true;
                }
                else if (b.y==b.w && (sz<b.y)!=(tz<b.y))
                {
                    float t=(b.y-sz)/(tz-sz), q=Mathf.Lerp(sx,tx,t);
                    if (q>=b.x && q<=b.z && Mathf.Lerp(sy,ty,t)<maxY) return true;
                }
            }
            return false;
        }
    }
}
