using System;
using System.Collections.Generic;
using CivilTwin.Core;
using UnityEngine;

namespace CivilTwin.Runtime
{
    /// <summary>
    /// 고층 건물 시공 단계 3D (2026-12-09, 쌍용건설 마리나베이샌즈 호텔). 시공 단계 화면의 [3D로 보기]에서
    /// 그날 다 된 부분(Core/TowerProgress)을 실제 위치(OpenStreetMap 윤곽 → EPSG:3414) 위에 그린다:
    ///   세 동: 서측 동(곧게)과 동측 동(바닥에서 벌어졌다가 23층에서 만남)을 층마다 한 덩어리씩
    ///   가설 스트럿: 1·2동의 8·14·20층 (노란색, 상량 때 뜯음 — 가정)
    ///   스카이파크: 1·2동 꼭대기 철골(지상 조립 작업 진행률), 인양한 조각, 지금 올라가는 조각(그날 높이)
    /// 동의 길이·폭, 벌어진 모양, 조각 순서는 그림용 가정이다 (TowerReportPart의 가정 줄).
    /// </summary>
    public sealed class TowerStage3D : MonoBehaviour
    {
        private const double SkyParkThickness = 6.0;

        private LocalFrame _frame;
        private bool _hasFrame;
        private DamSectionView _view;
        private GameObject _root;
        private DateTime _shownDate = DateTime.MinValue;
        private bool _visible;
        private readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();

        public bool Visible => _visible;

        public void Initialize(LocalFrame frame, DamSectionView view)
        {
            _frame = frame;
            _hasFrame = true;
            _view = view;
            Hide();
        }

        private void LateUpdate()
        {
            TowerSpec t = _view != null ? _view.Tower : null;
            bool want = t != null && _view.IsOpen && _view.Is3D && _hasFrame;
            if (want && !_visible) { _visible = true; _shownDate = DateTime.MinValue; if (_root == null) _root = new GameObject("TowerStage3D"); _root.SetActive(true); FocusCamera(t); }
            else if (!want && _visible) Hide();
            if (_visible && _view.CurrentDate != _shownDate) Rebuild(t);
        }

        private void Hide()
        {
            _visible = false;
            if (_root != null) _root.SetActive(false);
        }

        private double Ground => 4.0;   // 호텔 자리 지반고 (Tools/make-mbs-dem.py와 같은 값)

        private void FocusCamera(TowerSpec t)
        {
            var controller = GetComponent<OrbitCameraController>();
            if (controller == null) return;
            t.FromAxis(t.TowerStation(1), 0, out double e, out double n);
            t.Axis(out double ue, out double un, out _, out _);
            double heading = Math.Atan2(ue, un) * 180.0 / Math.PI;   // 축 방향 (북에서 시계 방향)
            // yaw = 보는 방향 (0 = 북쪽을 봄)
            controller.LookFrom(_frame.ToLocal(e, n, Ground + 150.0), heading - 20.0, 12.0, 720.0, 150.0);   // 남쪽에서 축을 거의 따라 본다: 1동의 벌어진 두 동과 스트럿이 보이고, 주시점을 높여 스카이파크가 위쪽 상자에 가리지 않게
        }

        private void Rebuild(TowerSpec t)
        {
            _shownDate = _view.CurrentDate;
            ConstructionSchedule s = _view.Schedule;
            if (s == null) return;
            TowerState st = TowerProgress.At(t, s, _shownDate);

            var west = new MeshData(); var east = new MeshData(); var struts = new MeshData(); var sky = new MeshData(); var lifting = new MeshData();
            double half = t.TowerLength / 2.0, leg = t.TowerWidth / 2.0;
            int whole = (int)Math.Floor(st.Floors + 1e-9);
            double part = st.Floors - whole;
            for (int i = 0; i < t.Towers.Count; i++)
            {
                HotelTower tw = t.Towers[i];
                t.ToAxis(tw.East, tw.North, out double sc, out double vc);
                // 서측 동: v = vc − leg … vc (곧게).  동측 동: 서측 동 바로 옆에서 Gap(z)만큼 동쪽으로 벌어진다.
                double vWest0 = vc - leg;
                for (int f = 0; f < whole + (part > 0.02 ? 1 : 0); f++)
                {
                    double z0 = t.FloorHeight(f), z1 = f < whole ? t.FloorHeight(f + 1) : t.FloorHeight(f + part);
                    if (z1 - z0 < 0.05) continue;
                    MeshData wm = f < whole ? west : lifting;   // 짓는 중인 층은 밝게
                    wm.Hexa(Corners(t, sc - half, sc + half, vWest0, vWest0 + leg, z0, vWest0, vWest0 + leg, z1));
                    double g0 = t.Gap(tw, z0), g1 = t.Gap(tw, z1);
                    MeshData em = f < whole ? east : lifting;
                    em.Hexa(Corners(t, sc - half, sc + half, vc + g0, vc + g0 + leg, z0, vc + g1, vc + g1 + leg, z1));
                }
                if (tw.Inclined)
                    foreach (int f in st.Struts)
                    {
                        double z = t.FloorHeight(f) + 1.5, g = t.Gap(tw, z);
                        if (g < 1.0) continue;
                        foreach (double ds in new[] { -half * 0.6, 0.0, half * 0.6 })
                            struts.Hexa(Corners(t, sc + ds - 2.0, sc + ds + 2.0, vc - 0.5, vc + g + 0.5, z - 2.0, vc - 0.5, vc + g + 0.5, z + 2.0));   // 그림용 굵기 4 m
                    }
                // 꼭대기 철골 (1·2동, 현장 조립): 지상 조립·인양 장비 작업의 진행률만큼
                if (i < 2 && st.TopFrames > 0)
                    sky.Hexa(SkyBlock(t, sc - half, sc - half + t.TowerLength * st.TopFrames, 0, 1, t.SkyParkHeight));
            }
            for (int k = 0; k < t.Segments.Count; k++)
            {
                SkyParkSegment g = t.Segments[k];
                if (k < st.LiftedSegments) sky.Hexa(SkyBlock(t, g.From, g.To, g.WidthFrom, g.WidthTo, t.SkyParkHeight));
                else if (k == st.LiftedSegments && st.LiftingFraction > 0)
                    lifting.Hexa(SkyBlock(t, g.From, g.To, g.WidthFrom, g.WidthTo, t.SkyParkHeight * st.LiftingFraction));   // 올라가는 중
            }
            Put("West", west, new Color(0.82f, 0.82f, 0.80f));
            Put("East", east, new Color(0.74f, 0.78f, 0.84f));
            Put("Struts", struts, new Color(0.95f, 0.80f, 0.25f));
            Put("SkyPark", sky, new Color(0.55f, 0.70f, 0.55f));
            Put("Working", lifting, new Color(1.00f, 0.62f, 0.25f));
        }

        /// <summary>스카이파크 덩어리: 축 위 [a, b], 폭 방향 몫 [w0, w1] (폭 40 m, 캔틸레버 끝으로 갈수록 좁게 — 그림용)</summary>
        private Vector3[] SkyBlock(TowerSpec t, double a, double b, double w0, double w1, double z)
        {
            double cantStart = t.AxisLength - t.Cantilever;
            double W(double s) => s <= cantStart ? t.SkyParkWidth : t.SkyParkWidth * (1.0 - 0.6 * (s - cantStart) / t.Cantilever);
            double v0a = -W(a) / 2 + W(a) * w0, v1a = -W(a) / 2 + W(a) * w1, v0b = -W(b) / 2 + W(b) * w0, v1b = -W(b) / 2 + W(b) * w1;
            double z0 = Ground + z, z1 = z0 + SkyParkThickness;
            return new[]
            {
                P(t, a, v0a, z0), P(t, a, v1a, z0), P(t, b, v1b, z0), P(t, b, v0b, z0),
                P(t, a, v0a, z1), P(t, a, v1a, z1), P(t, b, v1b, z1), P(t, b, v0b, z1),
            };
        }

        /// <summary>아래 사각형(축 a ~ b, 폭 v0 ~ v1, 높이 z0)과 위 사각형(같은 축 범위, 폭 u0 ~ u1, 높이 z1) → 꼭짓점 8개</summary>
        private Vector3[] Corners(TowerSpec t, double a, double b, double v0, double v1, double z0, double u0, double u1, double z1)
        {
            double g0 = Ground + z0, g1 = Ground + z1;
            return new[]
            {
                P(t, a, v0, g0), P(t, a, v1, g0), P(t, b, v1, g0), P(t, b, v0, g0),
                P(t, a, u0, g1), P(t, a, u1, g1), P(t, b, u1, g1), P(t, b, u0, g1),
            };
        }

        private Vector3 P(TowerSpec t, double s, double v, double z)
        {
            t.FromAxis(s, v, out double e, out double n);
            return _frame.ToLocal(e, n, z).ToVector3();
        }

        private void Put(string name, MeshData data, Color color)
        {
            Transform tr = _root.transform.Find(name);
            GameObject go;
            if (tr == null)
            {
                go = new GameObject(name);
                go.transform.SetParent(_root.transform, false);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(color);
            }
            else go = tr.gameObject;
            var filter = go.GetComponent<MeshFilter>();
            if (filter.sharedMesh != null) Destroy(filter.sharedMesh);
            filter.sharedMesh = data.ToMesh();
            go.SetActive(data.Count > 0);
        }

        private Material MaterialFor(Color color)
        {
            if (_materials.TryGetValue(color, out Material m)) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "TowerStage" };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.25f);
            _materials[color] = m;
            return m;
        }

        /// <summary>꼭짓점 8개(아래 0~3, 위 4~7, 같은 순서로 돎)짜리 육면체들. 면마다 꼭짓점을 따로 둬 모서리가 각지게 보인다.</summary>
        private sealed class MeshData
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<int> _t = new List<int>();
            public int Count => _t.Count;

            public void Hexa(Vector3[] c)
            {
                Vector3 center = Vector3.zero;
                foreach (Vector3 p in c) center += p;
                center /= 8f;
                int[,] faces = { { 0, 1, 2, 3 }, { 4, 7, 6, 5 }, { 0, 4, 5, 1 }, { 1, 5, 6, 2 }, { 2, 6, 7, 3 }, { 3, 7, 4, 0 } };
                for (int f = 0; f < 6; f++)
                {
                    int s = _v.Count;
                    Vector3 q0 = c[faces[f, 0]], q1 = c[faces[f, 1]], q2 = c[faces[f, 2]];
                    for (int k = 0; k < 4; k++) _v.Add(c[faces[f, k]]);
                    Vector3 n = Vector3.Cross(q1 - q0, q2 - q0);
                    bool outward = Vector3.Dot(n, (q0 + q2) / 2f - center) > 0f;   // Unity: 앞에서 볼 때 시계 방향이 앞면
                    if (outward) _t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
                    else _t.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                }
            }

            public Mesh ToMesh()
            {
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(_v);
                m.SetTriangles(_t, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
