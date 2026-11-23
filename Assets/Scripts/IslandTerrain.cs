using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 둥글지만 자연스러운(노이즈 해안선) 섬 지형을 절차적으로 생성한다.
/// - 원형 falloff + Perlin fBm 으로 organic 해안/언덕.
/// - 멀리 보이는 화산(원뿔 + 분화구) 융기.
/// - 화산에서 흘러내려 길을 가로막는 용암 강의 도랑(trench)을 같은 경로로 파낸다.
/// - 높이/경사에 따라 모래·잔디·바위 정점색을 구워 Custom/VertexColorLit 로 그린다.
/// - MeshCollider 자동 부착(테이블이 위를 걸음). ExecuteAlways 라 에디터에서도 보이고 파라미터로 편집.
/// 좌표는 월드 기준(이 GameObject 는 원점에 둔다).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
[RequireComponent(typeof(MeshCollider))]
public class IslandTerrain : MonoBehaviour
{
    [Header("지형 크기/해상도")]
    public float size = 700f;
    [Range(32, 720)] public int resolution = 170;   // 협곡 벽을 가파르게/연속으로 표현하려면 높여야 함(격자간격 작아짐). 좁은 협곡일수록 더 높게.
    [Tooltip("섬 전체를 균등 축소(1=원본). 0.5면 모든 지형/좌표가 절반 월드크기. 노이즈 패턴은 보존(공개 함수가 world=scale×design(world/scale)).")]
    public float worldScale = 1f;

    [Header("섬 모양")]
    public Vector2 islandCenter = new Vector2(0f, 127f);
    public float islandRadius = 150f;   // 해안선(높이=물높이) 반경
    public float shoreWidth = 46f;      // 해안 falloff 폭
    public float landHeight = 6f;       // 기본 육지 높이(물 위)
    public float seabedDepth = 10f;     // 물 아래 바닥 깊이
    public float coastNoise = 34f;      // 해안선 일그러짐(자연스러움)
    public float hillHeight = 7f;
    public float hillScale = 0.012f;
    public float waterLevel = 0f;
    public int seed = 1234;

    [Header("스폰 착지 언덕 (초기 리스폰 지점)")]
    public Vector2 spawnHillCenter = new Vector2(0f, 0f);
    public float spawnHillRadius = 24f;
    public float spawnHillHeight = 5.5f;

    [Header("스폰 바다쪽 방어 능선 (사용 안 함 — 오목 분지로 대체)")]
    public bool seaBarrier = false;
    public Vector2 barrierA = new Vector2(-44f, 4f);
    public Vector2 barrierB = new Vector2(80f, 4f);
    public float barrierHeight = 19f;
    public float barrierHalfWidth = 13f;

    [Header("스폰 오목 분지 (테이블이 굴러나가지 않게 아주 약간 오목) — design 좌표")]
    public bool spawnDish = true;
    public Vector2 spawnDishCenter = new Vector2(16f, 30f);  // = 월드 스폰 (8,15)
    public float spawnDishRadius = 26f;                      // design (~13 월드)
    public float spawnDishDepth = 3f;                        // design (~1.5 월드) — 아주 약간

    [Header("창고 구멍 수직 샤프트 (빙산씬 통로 — 뚜껑 아래 지형을 실제로 뚫음) — world 좌표")]
    public bool holeShaft = false;
    public float holeShaftXWorld = -46.3f;    // HoleLid 월드 XZ
    public float holeShaftZWorld = 45.7f;
    public float holeShaftRadiusWorld = 1.9f; // 완전 카브 반경(DarkTube 원통이 내벽을 감쌈)
    public float holeShaftEdgeWorld = 1.8f;   // 바깥 blend
    public float holeShaftFloorWorld = -28f;  // 샤프트 바닥(world y)

    [Header("화산")]
    public Vector2 volcanoCenter = new Vector2(36f, 188f);
    public float volcanoRadius = 70f;
    public float volcanoHeight = 64f;
    public float craterRadius = 14f;
    public float craterDepth = 6f;
    [Tooltip("화산 콘 위에서의 용암 채널(협곡) 깊이. 깊은 슬롯 대신 경사면을 타고 흐르는 얕은 채널이 되게. 콘 밖(vd≥volcanoRadius)엔 영향 0 → 강/협곡 불변.")]
    public float volcanoChannelDepth = 5f;

    [Header("용암 강 (도랑)")]
    public Vector2[] riverPath = new Vector2[] {
        new Vector2(36f, 188f), new Vector2(20f, 120f), new Vector2(2f, 70f),
        new Vector2(0f, 46f), new Vector2(-22f, 8f), new Vector2(-60f, -38f), new Vector2(-120f, -90f)
    };
    public float riverWidth = 15f;
    public float riverDepth = 4.5f;

    [Header("협곡 하류(바다 쪽 끝) 평탄화 — design 좌표. 끝을 돌아가는 길을 평지 높이로 고름(올림+깎음, 바다 보존)")]
    public bool tailFlatten = true;
    public Vector2 tailFlatCenter = new Vector2(-36f, -6f);
    public float tailFlatRadius = 30f;
    [Tooltip("맞출 평지 높이(design) — 주변 평지(≈waterLevel+landHeight+α)와 같게")]
    public float tailFlatHeight = 11f;

    [Header("협곡 둑 평탄화(스폰 인접 구간 전체) — design 좌표. 협곡을 따라가는 캡슐(선분 A-B ± 반경) 안 양쪽 둑을 평지로")]
    public bool bankFlatten = true;
    public Vector2 bankFlatA = new Vector2(4f, 60f);
    public Vector2 bankFlatB = new Vector2(-26f, 0f);
    public float bankFlatRadius = 22f;
    [Tooltip("맞출 높이(design) — 스폰 접시 주변 평지와 같게(테이블 눈높이 아래)")]
    public float bankFlatHeight = 9.6f;

    [Header("로우폴리 페이셋 룩 — 폴리곤별 단색 + 미세 색 지터(플랫 셰이딩). 기본 꺼짐(사용자 원복 요청)")]
    public bool facetShading = false;
    [Tooltip("면별 밝기 지터(±) — '약간씩' 다르게. 0.05~0.08 권장.")]
    public float facetColorJitter = 0.06f;
    [Tooltip("불규칙한 삼각형과 협곡 윤곽에 맞춘 면 분할. 평지 높이와 강 경로는 유지한다.")]
    public bool naturalFacets = false;

    [Header("기린 케이지 아래 평탄화 — design 좌표")]
    public bool cageFlatten = true;
    public Vector2 cageFlatCenter = new Vector2(7.6f, 26.8f);
    public float cageFlatRadius = 16f;
    public float cageFlatHeight = 10f;

    [Header("스폰 착지 패드 — 하늘에서 떨어지는 착지점을 평평하게 — world 좌표")]
    [Tooltip("착지점이 스폰 언덕 북쪽 비탈(19°)에 걸려 테이블이 떨어지자마자 내리막으로 한 바퀴 구르던 문제(2026-11-09) 대응.")]
    public bool spawnPad = false;
    public Vector2 spawnPadCenterWorld = Vector2.zero;
    [Tooltip("완전히 평평한 반경(m)")]
    public float spawnPadRadiusWorld = 3f;
    [Tooltip("평평한 면에서 주변 지형으로 이어지는 폭(m)")]
    public float spawnPadBlendWorld = 3.5f;
    public float spawnPadHeightWorld = 5.2f;

    [Header("용암 협곡 (canyon)")]
    [Tooltip("강이 흐르는 협곡 — 국소 지형보다 이만큼 아래로 바닥을 판다(깊은 골짜기).")]
    public float canyonDepth = 10f;
    [Tooltip("협곡 바닥(평평, 용암 자리)의 절반 폭. 좁을수록 건너기 쉬움. 용암/사망 폭과 맞춤.")]
    public float canyonFloorHalf = 3.5f;
    [Tooltip("협곡 림(가장자리)까지의 절반 폭. (rimHalf-floorHalf)=벽 수평폭 → 작을수록 벽이 가파름(거의 수직).")]
    public float canyonRimHalf = 6f;
    [Tooltip("협곡 경로가 좌우로 자연스럽게 굽이치는 양(폭은 유지=메안더).")]
    public float canyonRimNoise = 1.2f;

    [Header("협곡 건너기 지형 — 출발 쪽 대지를 높이고 건너편 가장자리를 살짝 들어 올림 — design 좌표")]
    [Tooltip("켜면 highSide 쪽 대지를 통째로 올리고, 반대쪽 협곡 가장자리를 들어 올려 '높은 데서 떨어져 건너편 경사에 부딪혀 안착'하는 단면을 만든다. 협곡 폭·바닥·용암은 그대로(바닥은 변형 전 지형 기준). 기본 false — Jungle만 켬.")]
    public bool crossingShape = false;
    [Tooltip("높일 쪽(SignedSideOfRiver 부호). 정글의 스폰/기린 쪽 = +1")]
    public float highSide = 1f;
    [Tooltip("출발 쪽 대지를 올리는 높이")]
    public float highBankRaise = 6f;
    [Tooltip("강에서 이 거리까지는 전부 올리고")]
    public float highBankFullDist = 70f;
    [Tooltip("이 거리에서 원래 높이로 돌아간다(사이는 완만한 경사)")]
    public float highBankFadeDist = 140f;
    [Tooltip("건너편 가장자리가 들린 높이")]
    public float landingLipHeight = 1.8f;
    [Tooltip("들린 가장자리가 평지로 내려오는 폭 — 협곡에서 멀어질수록 낮아지는 경사면")]
    public float landingLipWidth = 9f;
    [Tooltip("가장자리 경사 곡선(1=직선, 클수록 끝만 말려 올라감)")]
    public float landingLipCurve = 1.7f;
    [Tooltip("원지형이 물 위 이 높이보다 낮으면 변형 0(해안선 보존, 협곡이 얕아지는 어귀에서 좌우 높이가 어긋나지 않게)")]
    public float crossingLandLow = 3.5f;
    [Tooltip("원지형이 물 위 이 높이 이상이면 변형 전부 적용")]
    public float crossingLandHigh = 9f;
    [Tooltip("화산 콘 위로 올라가며 변형이 사라지는 구간(cone 0 → 이 값)")]
    public float crossingConeFade = 0.4f;
    [Tooltip("강 경로 양 끝(분화구·바다 끝)에서 변형이 사라지는 길이 — 끝 너머에서 좌우 부호가 갈리는 선에 단차가 생기지 않게")]
    public float crossingEndFade = 30f;

    /// <summary>협곡 림 절반 폭(노이즈 포함 대략 최대). 리스폰이 협곡 밖인지 판정에 사용. (월드 스케일 반영)</summary>
    public float CanyonRimHalf => (Mathf.Max(0.4f, canyonFloorHalf + Mathf.Abs(canyonRimNoise))
        + Mathf.Max(0.6f, canyonRimHalf - canyonFloorHalf)) * worldScale;

    Mesh mesh;
    Mesh physMesh;   // 페이셋 모드일 때 콜라이더용 공유 정점 메시(쿠킹 비용 절감 — 지오메트리는 동일)
    int hash, builtHash = -1;

    void OnEnable() { Rebuild(); }
    void OnValidate() { if (isActiveAndEnabled) Rebuild(); }

    int ParamHash()
    {
        unchecked
        {
            int h = 17;
            h = h * 31 + size.GetHashCode();
            h = h * 31 + resolution;
            h = h * 31 + worldScale.GetHashCode();
            h = h * 31 + islandCenter.GetHashCode();
            h = h * 31 + islandRadius.GetHashCode();
            h = h * 31 + shoreWidth.GetHashCode();
            h = h * 31 + landHeight.GetHashCode();
            h = h * 31 + seabedDepth.GetHashCode();
            h = h * 31 + coastNoise.GetHashCode();
            h = h * 31 + hillHeight.GetHashCode() + hillScale.GetHashCode();
            h = h * 31 + spawnHillCenter.GetHashCode() + spawnHillRadius.GetHashCode() + spawnHillHeight.GetHashCode();
            h = h * 31 + (seaBarrier ? 1 : 0) + barrierA.GetHashCode() + barrierB.GetHashCode() + barrierHeight.GetHashCode() + barrierHalfWidth.GetHashCode();
            h = h * 31 + (spawnDish ? 1 : 0) + spawnDishCenter.GetHashCode() + spawnDishRadius.GetHashCode() + spawnDishDepth.GetHashCode();
            h = h * 31 + seed;
            h = h * 31 + volcanoCenter.GetHashCode() + volcanoRadius.GetHashCode() + volcanoHeight.GetHashCode();
            h = h * 31 + craterRadius.GetHashCode() + craterDepth.GetHashCode() + volcanoChannelDepth.GetHashCode();
            h = h * 31 + riverWidth.GetHashCode() + riverDepth.GetHashCode();
            h = h * 31 + canyonDepth.GetHashCode() + canyonFloorHalf.GetHashCode() + canyonRimHalf.GetHashCode() + canyonRimNoise.GetHashCode();
            h = h * 31 + (tailFlatten ? 1 : 0) + tailFlatCenter.GetHashCode() + tailFlatRadius.GetHashCode() + tailFlatHeight.GetHashCode();
            h = h * 31 + (bankFlatten ? 1 : 0) + bankFlatA.GetHashCode() + bankFlatB.GetHashCode() + bankFlatRadius.GetHashCode() + bankFlatHeight.GetHashCode();
            h = h * 31 + (cageFlatten ? 1 : 0) + cageFlatCenter.GetHashCode() + cageFlatRadius.GetHashCode() + cageFlatHeight.GetHashCode();
            h = h * 31 + (spawnPad ? 1 : 0) + spawnPadCenterWorld.GetHashCode() + spawnPadRadiusWorld.GetHashCode() + spawnPadBlendWorld.GetHashCode() + spawnPadHeightWorld.GetHashCode();
            h = h * 31 + (facetShading ? 1 : 0) + facetColorJitter.GetHashCode();
            h = h * 31 + (naturalFacets ? 1 : 0);
            h = h * 31 + (crossingShape ? 1 : 0) + highSide.GetHashCode() + highBankRaise.GetHashCode();
            h = h * 31 + highBankFullDist.GetHashCode() + highBankFadeDist.GetHashCode();
            h = h * 31 + landingLipHeight.GetHashCode() + landingLipWidth.GetHashCode() + landingLipCurve.GetHashCode();
            h = h * 31 + crossingLandLow.GetHashCode() + crossingLandHigh.GetHashCode() + crossingConeFade.GetHashCode() + crossingEndFade.GetHashCode();
            if (riverPath != null) foreach (var p in riverPath) h = h * 31 + p.GetHashCode();
            return h;
        }
    }

    void Rebuild()
    {
        hash = ParamHash();
        if (hash == builtHash && mesh != null) return;

        int res = Mathf.Clamp(resolution, 8, 720);
        int vside = res + 1;
        float half = size * 0.5f;
        float step = size / res;

        var verts = new Vector3[vside * vside];
        var cols = new Color[vside * vside];
        var tris = new int[res * res * 6];

        for (int z = 0; z < vside; z++)
        {
            for (int x = 0; x < vside; x++)
            {
                int i = z * vside + x;
                float wx = -half + x * step;
                float wz = -half + z * step;
                if (naturalFacets && x > 0 && x < res && z > 0 && z < res)
                {
                    // Move vertices horizontally only. Equal floor heights remain exactly equal.
                    wx += (Hash01(i * 2 + seed) - 0.5f) * step * 0.6f;
                    wz += (Hash01(i * 2 + seed + 7919) - 0.5f) * step * 0.6f;
                }
                float h = HeightDesign(wx, wz);   // design 좌표로 메시 생성 후 아래에서 worldScale 적용
                verts[i] = new Vector3(wx, h, wz);
            }
        }
        // 경사 계산용으로 한 번 채운 뒤 색 결정
        for (int z = 0; z < vside; z++)
        {
            for (int x = 0; x < vside; x++)
            {
                int i = z * vside + x;
                float wx = verts[i].x, wz = verts[i].z, h = verts[i].y;
                float slope = Slope(verts, x, z, vside, step);
                cols[i] = VertexColor(wx, wz, h, slope);
            }
        }

        int t = 0;
        for (int z = 0; z < res; z++)
        {
            for (int x = 0; x < res; x++)
            {
                int i = z * vside + x;
                int a=i, b=i+vside, c=i+1, d=i+vside+1;
                bool alternate=naturalFacets && Hash01(i+seed+3571)>.5f;
                if(naturalFacets)
                {
                    bool originalValid=Vector3.Cross(verts[b]-verts[a],verts[c]-verts[a]).y>0f
                        && Vector3.Cross(verts[b]-verts[c],verts[d]-verts[c]).y>0f;
                    bool alternateValid=Vector3.Cross(verts[b]-verts[a],verts[d]-verts[a]).y>0f
                        && Vector3.Cross(verts[d]-verts[a],verts[c]-verts[a]).y>0f;
                    alternate=alternateValid && (alternate || !originalValid);
                }
                if(alternate){tris[t++]=a;tris[t++]=b;tris[t++]=d;tris[t++]=a;tris[t++]=d;tris[t++]=c;}
                else {tris[t++]=a;tris[t++]=b;tris[t++]=c;tris[t++]=c;tris[t++]=b;tris[t++]=d;}
            }
        }
        if(naturalFacets && canyonRimNoise==0f)ConformCanyon(ref verts,ref cols,ref tris);
        // Render and collision use the same refined surface.
        if (worldScale != 1f)
            for (int i = 0; i < verts.Length; i++) verts[i] *= worldScale;

        if (mesh == null) { mesh = new Mesh { name = "IslandMesh" }; mesh.hideFlags = HideFlags.DontSave; }
        mesh.Clear();

        if (facetShading)
        {
            // ★로우폴리 페이셋: 삼각형별 정점 분리 + '면 단색'(코너 평균색 × 면별 미세 지터)
            //   → 폴리곤 하나하나가 살짝 다른 색으로 읽히고, 노멀도 면 단위(플랫 셰이딩)가 된다.
            int triCount = tris.Length / 3;
            var fv = new Vector3[tris.Length];
            var fc = new Color[tris.Length];
            var ft = new int[tris.Length];
            for (int f = 0; f < triCount; f++)
            {
                int a = tris[f * 3], b = tris[f * 3 + 1], c = tris[f * 3 + 2];
                Color avg = (cols[a] + cols[b] + cols[c]) / 3f;
                float j = 1f + (Hash01(f * 3 + seed) - 0.5f) * 2f * facetColorJitter;
                avg = new Color(Mathf.Clamp01(avg.r * j), Mathf.Clamp01(avg.g * j), Mathf.Clamp01(avg.b * j), 1f);
                fv[f * 3] = verts[a]; fv[f * 3 + 1] = verts[b]; fv[f * 3 + 2] = verts[c];
                fc[f * 3] = avg; fc[f * 3 + 1] = avg; fc[f * 3 + 2] = avg;
                ft[f * 3] = f * 3; ft[f * 3 + 1] = f * 3 + 1; ft[f * 3 + 2] = f * 3 + 2;
            }
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = fv;
            mesh.colors = fc;
            mesh.triangles = ft;
        }
        else
        {
            mesh.indexFormat = (verts.Length > 65000)
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.triangles = tris;
        }
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = mesh;
        var mc = GetComponent<MeshCollider>();
        mc.sharedMesh = null;
        if (facetShading)
        {
            // 물리는 공유 정점 메시(동일 지오메트리, 정점 1/6) — 96만 정점 쿠킹 방지
            if (physMesh == null) { physMesh = new Mesh { name = "IslandPhys" }; physMesh.hideFlags = HideFlags.DontSave; }
            physMesh.Clear();
            physMesh.indexFormat = (verts.Length > 65000)
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            physMesh.vertices = verts;
            physMesh.triangles = tris;
            physMesh.RecalculateBounds();
            mc.sharedMesh = physMesh;
        }
        else mc.sharedMesh = mesh;
        builtHash = hash;
    }

    // Split intersected triangles along both banks and both bottom edges. This removes
    // the grid-sized stair steps without widening the gorge or rounding its floor upward.
    void ConformCanyon(ref Vector3[] vertices,ref Color[] colors,ref int[] triangles)
    {
        float floor=Mathf.Max(.4f,canyonFloorHalf), rim=floor+Mathf.Max(.6f,canyonRimHalf-canyonFloorHalf);
        float[] cuts={-rim,-floor,floor,rim};
        var v=new List<Vector3>(vertices);var col=new List<Color>(colors);var signed=new List<float>(vertices.Length);
        foreach(var p in vertices)signed.Add(SignedDesign(p.x,p.z)*DistDesign(p.x,p.z));
        var output=new List<int>(triangles.Length+12000);
        var intersections=new Dictionary<(int,int,int),int>();
        int Intersection(int a,int b,int cut)
        {
            float level=cuts[cut];
            if(Mathf.Abs(signed[a]-level)<.00001f)return a;
            if(Mathf.Abs(signed[b]-level)<.00001f)return b;
            int lo=Mathf.Min(a,b),hi=Mathf.Max(a,b);var key=(lo,hi,cut);
            if(intersections.TryGetValue(key,out int found))return found;
            float u=(level-signed[lo])/(signed[hi]-signed[lo]);
            Vector3 p=Vector3.Lerp(v[lo],v[hi],u);
            // Keep the intersection on its shared grid edge. Projecting it onto the
            // river would fold triangles at bends and beyond the river endpoints.
            p.y=HeightDesign(p.x,p.z);
            int index=v.Count;v.Add(p);col.Add(VertexColor(p.x,p.z,p.y,0f));signed.Add(level);
            intersections.Add(key,index);return index;
        }
        void Emit(List<int> polygon)
        {
            for(int k=1;k+1<polygon.Count;k++)
            {
                int a=polygon[0],b=polygon[k],c=polygon[k+1];
                if(a==b||b==c||c==a)continue;
                float area=Vector3.Cross(v[b]-v[a],v[c]-v[a]).y;
                if(area==0f)continue;
                output.Add(a);output.Add(area>0?b:c);output.Add(area>0?c:b);
            }
        }
        for(int t=0;t<triangles.Length;t+=3)
        {
            int a=triangles[t],b=triangles[t+1],c=triangles[t+2];
            float min=Mathf.Min(signed[a],Mathf.Min(signed[b],signed[c]));
            float max=Mathf.Max(signed[a],Mathf.Max(signed[b],signed[c]));
            bool split=false;foreach(float cut in cuts)if(min<cut && max>cut){split=true;break;}
            if(!split){output.Add(a);output.Add(b);output.Add(c);continue;}
            var remaining=new List<int>{a,b,c};
            for(int cut=0;cut<cuts.Length && remaining.Count>=3;cut++)
            {
                var below=new List<int>(6);var above=new List<int>(6);
                for(int k=0;k<remaining.Count;k++)
                {
                    int from=remaining[k],to=remaining[(k+1)%remaining.Count];
                    bool fromBelow=signed[from]<=cuts[cut],toBelow=signed[to]<=cuts[cut];
                    (fromBelow?below:above).Add(from);
                    if(fromBelow!=toBelow){int at=Intersection(from,to,cut);below.Add(at);above.Add(at);}
                }
                Emit(below);remaining=above;
            }
            Emit(remaining);
        }
        vertices=v.ToArray();colors=col.ToArray();triangles=output.ToArray();
    }

    float Slope(Vector3[] v, int x, int z, int vside, float step)
    {
        int xl = Mathf.Max(0, x - 1), xr = Mathf.Min(vside - 1, x + 1);
        int zd = Mathf.Max(0, z - 1), zu = Mathf.Min(vside - 1, z + 1);
        float dx = (v[z * vside + xr].y - v[z * vside + xl].y) / ((xr - xl) * step + 1e-4f);
        float dz = (v[zu * vside + x].y - v[zd * vside + x].y) / ((zu - zd) * step + 1e-4f);
        return Mathf.Sqrt(dx * dx + dz * dz); // 0=평평, 클수록 가파름
    }

    // 결정적 면 지터용 정수 해시 → 0..1 (리빌드마다 동일)
    static float Hash01(int n)
    {
        n = (n << 13) ^ n;
        return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 2147483647f;
    }

    // GLSL식 smoothstep(edge0, edge1, x) → 0..1. (Unity Mathf.SmoothStep 은 의미가 달라서 직접 구현)
    static float SStep(float e0, float e1, float x)
    {
        if (Mathf.Abs(e1 - e0) < 1e-6f) return x < e0 ? 0f : 1f;
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    // (x,z)에서 선분 A-B 까지의 최단 거리(design 좌표).
    static float DistToSegDesign(float x, float z, Vector2 a, Vector2 b)
    {
        float abx = b.x - a.x, abz = b.y - a.y;
        float apx = x - a.x, apz = z - a.y;
        float len2 = abx * abx + abz * abz;
        float t = len2 > 1e-6f ? Mathf.Clamp01((apx * abx + apz * abz) / len2) : 0f;
        float cx = a.x + abx * t, cz = a.y + abz * t;
        float ddx = x - cx, ddz = z - cz;
        return Mathf.Sqrt(ddx * ddx + ddz * ddz);
    }

    float Fbm(float x, float z)
    {
        float s = seed * 0.1234f;
        float v = 0f, a = 0.5f, f = 1f;
        for (int o = 0; o < 4; o++)
        {
            v += a * (Mathf.PerlinNoise(x * f + s, z * f + s) - 0.5f);
            f *= 2.03f; a *= 0.5f;
        }
        return v; // 대략 -0.5..0.5
    }

    /// <summary>월드 (x,z) 의 최종 지형 높이. (worldScale 반영 — 외부는 항상 이걸 사용)</summary>
    public float HeightAt(float x, float z) => worldScale * HeightDesign(x / worldScale, z / worldScale);

    // design(원본 1배) 좌표계의 높이. 메시 생성/색/내부에서만 사용.
    float HeightDesign(float x, float z)
    {
        float dx = x - islandCenter.x, dz = z - islandCenter.y;
        float d = Mathf.Sqrt(dx * dx + dz * dz);
        // 해안선 일그러짐
        float coast = Fbm(x * 0.01f, z * 0.01f) * coastNoise;
        float dd = d + coast;
        // 안쪽(dd 작음)=1, 바깥(dd 큼)=0
        float landMask = 1f - SStep(islandRadius - shoreWidth * 0.5f, islandRadius + shoreWidth * 0.5f, dd);

        float seabed = waterLevel - seabedDepth;
        float h = Mathf.Lerp(seabed, waterLevel + landHeight, landMask);
        // 언덕
        h += hillHeight * Fbm(x * hillScale, z * hillScale) * landMask;

        // 스폰 착지 언덕(완만한 둔덕) — 초기 리스폰 지점을 약간 높게.
        if (spawnHillHeight != 0f && spawnHillRadius > 0.01f)
        {
            float shd = Mathf.Sqrt((x - spawnHillCenter.x) * (x - spawnHillCenter.x) + (z - spawnHillCenter.y) * (z - spawnHillCenter.y));
            float k = Mathf.Clamp01(1f - shd / spawnHillRadius);
            h += spawnHillHeight * (k * k * (3f - 2f * k)) * landMask;
        }

        // 스폰 바다(남)쪽 방어 능선 (기본 끔)
        if (seaBarrier && barrierHeight != 0f && barrierHalfWidth > 0.01f)
        {
            float bd = DistToSegDesign(x, z, barrierA, barrierB);
            float bk = Mathf.Clamp01(1f - bd / barrierHalfWidth);
            h += barrierHeight * (bk * bk * (3f - 2f * bk)) * landMask;
        }

        // 스폰 오목 분지 — 중심이 가장 낮은 완만한 그릇 모양(테이블이 자연스레 가운데로 모임).
        if (spawnDish && spawnDishDepth != 0f && spawnDishRadius > 0.01f)
        {
            float shd = Mathf.Sqrt((x - spawnDishCenter.x) * (x - spawnDishCenter.x) + (z - spawnDishCenter.y) * (z - spawnDishCenter.y));
            float k = Mathf.Clamp01(1f - shd / spawnDishRadius);
            h -= spawnDishDepth * (k * k * (3f - 2f * k)) * landMask;
        }

        // 화산 원뿔 + 평평한 바닥의 분화구 웅덩이
        float vdx = x - volcanoCenter.x, vdz = z - volcanoCenter.y;
        float vd = Mathf.Sqrt(vdx * vdx + vdz * vdz);
        float cone = Mathf.Clamp01(1f - vd / volcanoRadius);
        float volc = volcanoHeight * cone * cone;
        // 림 높이에서 craterDepth 만큼 내린 "평평한 바닥" → 용암이 고일 웅덩이
        float rimCone = Mathf.Clamp01(1f - craterRadius / volcanoRadius);
        float floorVolc = volcanoHeight * rimCone * rimCone - craterDepth;
        float inside = 1f - SStep(craterRadius * 0.65f, craterRadius, vd); // 안쪽 0.65R=1 → 림=0
        volc = Mathf.Lerp(volc, Mathf.Min(volc, floorVolc), inside);
        h += volc * landMask;

        // ★협곡 하류(바다 쪽 끝) 평탄화: 끝을 돌아가는 길(움푹 꺼졌다 창고 평지로 오르막)을 평지 높이로 고름.
        //   land 가드 — 이미 물 근처/바다인 곳은 유지(해안선 붕괴 방지), 육지만 목표 높이로 수렴.
        if (tailFlatten && tailFlatRadius > 0.01f)
        {
            float tfdx = x - tailFlatCenter.x, tfdz = z - tailFlatCenter.y;
            float tfd = Mathf.Sqrt(tfdx * tfdx + tfdz * tfdz);
            float tk = 1f - SStep(tailFlatRadius * 0.5f, tailFlatRadius, tfd);
            float landGuard = SStep(waterLevel + 1f, waterLevel + 5f, h);
            h = Mathf.Lerp(h, tailFlatHeight, tk * landGuard);
        }

        // ★협곡 둑 평탄화(캡슐): 스폰 인접 협곡 구간을 따라 양쪽 둑 전체를 평지 높이로 —
        //   둑이 언덕처럼 솟아 시야를 가리는 것 방지(협곡 자체는 이후 carve로 그대로 파임).
        //   ⚠️스폰 언덕/접시는 캡슐 밖(거리로 보존 확인됨).
        if (bankFlatten && bankFlatRadius > 0.01f)
        {
            float bfd = DistToSegDesign(x, z, bankFlatA, bankFlatB);
            float bk2 = 1f - SStep(bankFlatRadius * 0.5f, bankFlatRadius, bfd);
            float landGuard2 = SStep(waterLevel + 1f, waterLevel + 5f, h);
            h = Mathf.Lerp(h, bankFlatHeight, bk2 * landGuard2);
        }

        // ★기린 케이지 아래 평탄화(완만한 경사 제거)
        if (cageFlatten && cageFlatRadius > 0.01f)
        {
            float cfdx = x - cageFlatCenter.x, cfdz = z - cageFlatCenter.y;
            float cfd = Mathf.Sqrt(cfdx * cfdx + cfdz * cfdz);
            float ck = 1f - SStep(cageFlatRadius * 0.5f, cageFlatRadius, cfd);
            float landGuard3 = SStep(waterLevel + 1f, waterLevel + 5f, h);
            h = Mathf.Lerp(h, cageFlatHeight, ck * landGuard3);
        }

        if (spawnPad && worldScale > 1e-4f)
        {
            float pwx = x * worldScale - spawnPadCenterWorld.x;
            float pwz = z * worldScale - spawnPadCenterWorld.y;
            float pd = Mathf.Sqrt(pwx * pwx + pwz * pwz);
            float pk = 1f - SStep(spawnPadRadiusWorld, spawnPadRadiusWorld + Mathf.Max(0.01f, spawnPadBlendWorld), pd);
            float landGuard4 = SStep(waterLevel + 1f, waterLevel + 5f, h);
            h = Mathf.Lerp(h, spawnPadHeightWorld / worldScale, pk * landGuard4);
        }

        // 용암 강 협곡(canyon): 강 중심으로 갈수록 국소 지형보다 canyonDepth 만큼 내려간 바닥 → 깊고 좁은 골짜기.
        // 바닥(floorHalf 안)은 평평(용암 자리), floorHalf~rimHalf 가 '벽'(폭=rimHalf-floorHalf, 작을수록 가파름).
        // 노이즈는 floor/rim 을 같은 양만큼 밀어 '폭은 유지하며 굽이치게'(메안더) → 림을 줄이면 실제로 좁아짐.
        float rd, riverSign = 0f, arcFromStart = 0f, arcToEnd = 0f;
        if (crossingShape) RiverInfoDesign(x, z, out rd, out riverSign, out arcFromStart, out arcToEnd);
        else rd = DistDesign(x, z);
        float edge = Fbm(x * 0.04f, z * 0.04f) * canyonRimNoise;
        float wall = Mathf.Max(0.6f, canyonRimHalf - canyonFloorHalf);  // 벽 수평폭
        float floorHalf = Mathf.Max(0.4f, canyonFloorHalf + edge);
        float rimHalf = floorHalf + wall;
        // 협곡을 파는 양과 바닥 높이는 아래 '건너기 지형' 변형 전의 지형(hBase)으로 정한다 → 폭·바닥·용암 불변.
        float hBase = h;
        if (crossingShape)
        {
            // 해안(낮은 땅)·화산 콘·강 경로 양 끝에서는 0으로 → 좌우 높이가 갈리는 선은 항상 파인 협곡 안에만 놓인다.
            float amount = SStep(waterLevel + crossingLandLow, waterLevel + crossingLandHigh, hBase)
                         * (1f - SStep(0f, Mathf.Max(1e-3f, crossingConeFade), cone))
                         * SStep(0f, Mathf.Max(1e-3f, crossingEndFade), Mathf.Min(arcFromStart, arcToEnd));
            if (amount > 0f)
            {
                if (riverSign * highSide > 0f)
                    // 출발 쪽: 대지를 통째로 올림(강에서 멀어지면 완만하게 원래 높이로)
                    h += highBankRaise * amount * (1f - SStep(highBankFullDist, Mathf.Max(highBankFullDist + 0.01f, highBankFadeDist), rd));
                else
                {
                    // 건너편: 가장자리가 가장 높고 협곡에서 멀어질수록 내려가는 경사면 → 떨어진 테이블을 평지 쪽으로 흘려보냄
                    float lt = Mathf.Clamp01((rd - rimHalf) / Mathf.Max(0.01f, landingLipWidth));
                    h += landingLipHeight * amount * Mathf.Pow(1f - lt, Mathf.Max(1f, landingLipCurve));
                }
            }
        }
        // ⚠️ 바다(원지형이 물높이 근처/아래)에선 협곡을 파지 않는다 → 바다로 인공 육교가 생기지 않게(용암도 바다로 안 뻗음).
        float landAmt = SStep(waterLevel + 0.5f, waterLevel + 4f, hBase);
        float carve = (1f - SStep(floorHalf, rimHalf, rd)) * landAmt; // 1=바닥 → 0=림 밖/바다
        // 화산 콘 위에선 협곡을 얕게(volcanoChannelDepth) → 정상 분화구에서 흘러나온 용암이
        // 깊은 슬롯이 아니라 경사면을 타고 흐르는 채널이 되어 자연스럽게 협곡으로 합류.
        // cone 은 vd≥volcanoRadius 에서 0 → 콘 밖에선 canyonDepth 그대로(강/협곡 형태 불변).
        float localCanyonDepth = Mathf.Lerp(canyonDepth, volcanoChannelDepth, cone);
        float floorTarget = Mathf.Max(hBase - localCanyonDepth, waterLevel + 1.0f); // 물 위 유지
        h = Mathf.Lerp(h, floorTarget, carve);

        // ★창고 구멍 수직 샤프트: 뚜껑(HoleLid) 아래 지형을 좁고 깊게 뚫음 — 테이블이 실제로 떨어져
        //   어두운 원통(DarkTube) 속을 낙하하다 빙산씬으로 전환. (params는 world 좌표 — trench 패턴)
        if (holeShaft)
        {
            float swx = x * worldScale - holeShaftXWorld;
            float swz = z * worldScale - holeShaftZWorld;
            float sd = Mathf.Sqrt(swx * swx + swz * swz);
            if (sd < holeShaftRadiusWorld + holeShaftEdgeWorld)
            {
                float floorDesign = holeShaftFloorWorld / worldScale;
                float t = SStep(holeShaftRadiusWorld, holeShaftRadiusWorld + holeShaftEdgeWorld, sd); // 0=중심 1=밖
                h = Mathf.Lerp(Mathf.Min(h, floorDesign), h, t);
            }
        }

        return h;
    }

    Color VertexColor(float x, float z, float h, float slope)
    {
        Color sand = new Color(0.84f, 0.76f, 0.55f);
        Color grass = new Color(0.28f, 0.49f, 0.21f);
        Color grassDry = new Color(0.45f, 0.5f, 0.26f);
        Color rock = new Color(0.34f, 0.28f, 0.24f);
        Color scorch = new Color(0.16f, 0.09f, 0.07f);

        float rd = DistDesign(x, z);
        if (rd < riverWidth * 0.75f)  // 용암 강 둑: 그을린 바위
            return Color.Lerp(scorch, rock, SStep(0f, riverWidth * 0.75f, rd));

        // 해변(낮은 곳) → 모래
        float beach = 1f - SStep(waterLevel + 0.2f, waterLevel + 2.2f, h);
        Color c = Color.Lerp(grass, sand, beach);
        // 마른 풀 변주
        c = Color.Lerp(c, grassDry, Mathf.Clamp01(Fbm(x * 0.05f, z * 0.05f) + 0.5f) * 0.35f * (1f - beach));
        // 경사/높은 곳 → 바위(화산 사면)
        float rocky = SStep(0.55f, 1.3f, slope);
        float high = SStep(volcanoHeight * 0.35f, volcanoHeight * 0.8f, h - waterLevel);
        c = Color.Lerp(c, rock, Mathf.Clamp01(Mathf.Max(rocky, high)));
        return c;
    }

    // ---------- 용암 강 경로 유틸 (지형/용암/사망 판정 공유) ----------
    // 공개(월드 스케일 반영) — 외부(JungleStage/LavaRiver)는 이것들을 사용.
    public float DistanceToRiver(float x, float z) => worldScale * DistDesign(x / worldScale, z / worldScale);
    public Vector2 NearestRiverPoint(float x, float z) => worldScale * NearestDesign(x / worldScale, z / worldScale);
    public float SignedSideOfRiver(float x, float z) => SignedDesign(x / worldScale, z / worldScale);   // 부호는 스케일 무관
    public Vector2 RiverPoint(float u) => worldScale * RiverPointDesign(u);

    float DistDesign(float x, float z)
    {
        if (riverPath == null || riverPath.Length < 2) return 1e9f;
        Vector2 p = new Vector2(x, z);
        float best = 1e9f;
        for (int i = 0; i < riverPath.Length - 1; i++)
            best = Mathf.Min(best, DistSegment(p, riverPath[i], riverPath[i + 1]));
        return best;
    }

    // 강까지의 거리 + 좌우 부호 + 가장 가까운 점이 경로의 시작/끝에서 얼마나 떨어졌는지(경로를 따라 잰 길이).
    void RiverInfoDesign(float x, float z, out float dist, out float sign, out float fromStart, out float toEnd)
    {
        dist = 1e9f; sign = 0f; fromStart = 0f; toEnd = 0f;
        if (riverPath == null || riverPath.Length < 2) return;
        Vector2 p = new Vector2(x, z);
        float walked = 0f, nearest = 0f;
        for (int i = 0; i < riverPath.Length - 1; i++)
        {
            Vector2 a = riverPath[i], b = riverPath[i + 1];
            Vector2 ab = b - a; float len2 = ab.sqrMagnitude; float len = Mathf.Sqrt(len2);
            float t = len2 < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            float d = Vector2.Distance(p, a + ab * t);
            if (d < dist)
            {
                dist = d;
                sign = Mathf.Sign(ab.x * (p.y - a.y) - ab.y * (p.x - a.x));
                nearest = walked + len * t;
            }
            walked += len;
        }
        fromStart = nearest; toEnd = walked - nearest;
    }

    static float DistSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a; float len2 = ab.sqrMagnitude;
        float t = len2 < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
        return Vector2.Distance(p, a + ab * t);
    }

    Vector2 NearestDesign(float x, float z)
    {
        if (riverPath == null || riverPath.Length == 0) return new Vector2(x, z);
        if (riverPath.Length == 1) return riverPath[0];
        Vector2 p = new Vector2(x, z);
        float best = 1e9f; Vector2 bestPt = riverPath[0];
        for (int i = 0; i < riverPath.Length - 1; i++)
        {
            Vector2 a = riverPath[i], b = riverPath[i + 1];
            Vector2 ab = b - a; float len2 = ab.sqrMagnitude;
            float t = len2 < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            Vector2 q = a + ab * t;
            float d = Vector2.Distance(p, q);
            if (d < best) { best = d; bestPt = q; }
        }
        return bestPt;
    }

    float SignedDesign(float x, float z)
    {
        if (riverPath == null || riverPath.Length < 2) return 0f;
        Vector2 p = new Vector2(x, z);
        float best = 1e9f, sign = 0f;
        for (int i = 0; i < riverPath.Length - 1; i++)
        {
            Vector2 a = riverPath[i], b = riverPath[i + 1];
            Vector2 ab = b - a; float len2 = ab.sqrMagnitude;
            float t = len2 < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            float d = Vector2.Distance(p, a + ab * t);
            if (d < best) { best = d; sign = Mathf.Sign(ab.x * (p.y - a.y) - ab.y * (p.x - a.x)); }
        }
        return sign;
    }

    Vector2 RiverPointDesign(float u)
    {
        if (riverPath == null || riverPath.Length == 0) return Vector2.zero;
        if (riverPath.Length == 1) return riverPath[0];
        u = Mathf.Clamp01(u);
        float f = u * (riverPath.Length - 1);
        int i = Mathf.Min((int)f, riverPath.Length - 2);
        return Vector2.Lerp(riverPath[i], riverPath[i + 1], f - i);
    }

    public int RiverSegments => (riverPath != null ? riverPath.Length : 0);
}
