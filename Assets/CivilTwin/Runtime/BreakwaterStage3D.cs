using System;
using System.Collections.Generic;
using CivilTwin.Core;
using UnityEngine;

namespace CivilTwin.Runtime
{
    /// <summary>
    /// 방파제 시공 단계 3D (2026-12-09, HL D&I한라 새만금 신항 방파제 연장). 시공 단계 화면의 [3D로 보기]에서
    /// 실제 위치(OpenStreetMap 윤곽 → EPSG:5186)에 지금 방파제 3.1 km와 연장 250 m의 케이슨·상치를 그날 진행대로 그린다.
    /// 높이는 도면 DL에서 평균해수면(DL +3.623)을 빼 위성 지형(바다 = 0 m)에 맞춘다. 물속(지반 개량·사석)은 바다 면에 가려 안 보인다.
    /// </summary>
    public sealed class BreakwaterStage3D : MonoBehaviour
    {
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
            BreakwaterSpec b = _view != null ? _view.Breakwater : null;
            bool want = b != null && _view.IsOpen && _view.Is3D && _hasFrame;
            if (want && !_visible) { _visible = true; _shownDate = DateTime.MinValue; if (_root == null) _root = new GameObject("BreakwaterStage3D"); _root.SetActive(true); FocusCamera(b); }
            else if (!want && _visible) Hide();
            if (_visible && _view.CurrentDate != _shownDate) Rebuild(b);
        }

        private void Hide()
        {
            _visible = false;
            if (_root != null) _root.SetActive(false);
        }

        private void FocusCamera(BreakwaterSpec b)
        {
            var controller = GetComponent<OrbitCameraController>();
            if (controller == null) return;
            b.Point(b.Extension * 0.5, 0, out double e, out double n);
            // 바다 쪽(남서)에서 북동쪽을 보며 연장부를 비스듬히 본다 — yaw = 보는 방향 (0 = 북쪽). 왼쪽 = 새 끝, 오른쪽 뒤 = 지금 방파제
            controller.LookFrom(_frame.ToLocal(e, n, 5.0), b.AxisAzimuth - 115.0, 22.0, 250.0, 80.0);
        }

        private void Rebuild(BreakwaterSpec b)
        {
            _shownDate = _view.CurrentDate;
            ConstructionSchedule s = _view.Schedule;
            if (s == null) return;
            BreakwaterState st = BreakwaterProgress.At(b, s, _shownDate);

            var old = new MeshData(); var caissons = new MeshData(); var cap = new MeshData(); var working = new MeshData();
            double hw = b.CaissonWidth / 2.0, capV0 = hw - b.CapWidth;   // 상치는 항내 쪽(v −)에 붙어 있다고 그림 (v + = 바다 쪽)
            double zLow = b.ToSurface(b.MoundTop), zCais = b.ToSurface(b.CaissonTop), zCap = b.ToSurface(b.CapTop), zCrest = b.ToSurface(b.Crest);
            // 지금 방파제 (1단계 3.1 km): 케이슨 + 상치 + 파라펫
            double sA = b.Extension, sB = b.Extension + b.ExistingLength;
            old.Hexa(Box(b, sA, sB, -hw, hw, zLow, zCais));
            old.Hexa(Box(b, sA, sB, -hw, -hw + b.CapWidth, zCais, zCap));
            old.Hexa(Box(b, sA, sB, -hw + b.CapWidth - 1.5, -hw + b.CapWidth, zCap, zCrest));
            // 연장 케이슨 (지금 끝에서 북쪽으로 한 함씩)
            int capped = (int)Math.Ceiling(st.Cap * b.Caissons - 1e-9);
            for (int k = 0; k < b.Caissons; k++)
            {
                double s1 = b.Extension - k * b.CaissonLength, s0 = Math.Max(0.0, s1 - b.CaissonLength);
                if (k < st.CaissonsSet)
                {
                    caissons.Hexa(Box(b, s0 + 0.15, s1 - 0.15, -hw, hw, zLow, zCais));
                    if (k < capped)
                    {
                        double top = k < capped - 1 || st.Cap >= 1 ? zCap : zCais + (zCap - zCais) * Math.Max(0.2, st.Cap * b.Caissons - (capped - 1));
                        cap.Hexa(Box(b, s0 + 0.15, s1 - 0.15, -hw, -hw + b.CapWidth, zCais, top));
                        if (st.Cap >= 1) cap.Hexa(Box(b, s0 + 0.15, s1 - 0.15, -hw + b.CapWidth - 1.5, -hw + b.CapWidth, zCap, zCrest));
                    }
                }
                else if (k == st.CaissonsSet && st.Setting > 0)
                {
                    // 물을 넣어 가라앉히는 중 (그림용): 처음 6 m 떠 있다가 마운드 위로 내려앉는다
                    double lift = 6.0 * (1.0 - st.Setting);
                    working.Hexa(Box(b, s0 + 0.15, s1 - 0.15, -hw, hw, zLow + lift, zCais + lift));
                }
            }
            Put("Existing", old, new Color(0.62f, 0.64f, 0.66f));
            Put("Caissons", caissons, new Color(0.82f, 0.82f, 0.80f));
            Put("Cap", cap, new Color(0.55f, 0.57f, 0.60f));
            Put("Working", working, new Color(1.00f, 0.62f, 0.25f));

            // 그날 일하는 배 (그림용 크기): 물속 작업은 바다 면에 가려 안 보이므로, 어디서 무엇을 하는지 배로 보여 준다
            var hull = new MeshData(); var crane = new MeshData(); var load = new MeshData();
            double sea = hw + 14.0;   // 케이슨 바다 쪽 면에서 14 m 떨어진 자리
            if (st.Dcm < 1 && _shownDate >= s.Works[1].Start)   // 지반 개량 시작일부터
            {
                double sc = b.Extension * (1.0 - st.Dcm);   // 지금 끝에서 북쪽으로 나아가며 개량
                Barge(hull, b, sc, sea, 50.0, 22.0);
                for (int k = -1; k <= 1; k++)   // 심층혼합처리선의 혼합 기둥 3개 (리더)
                    crane.Hexa(Box(b, sc + k * 8.0 - 1.0, sc + k * 8.0 + 1.0, sea - 1.0, sea + 1.0, 2.0, 32.0));
            }
            else if (st.Dcm >= 1 && st.Mound < 1)
            {
                double sc = b.Extension * (1.0 - st.Mound);
                Barge(hull, b, sc, sea, 40.0, 16.0);
                load.Hexa(Box(b, sc - 12.0, sc + 12.0, sea + 2.0, sea + 12.0, 2.0, 5.0));   // 실은 사석
            }
            else if (st.Setting > 0 || (st.CaissonsSet == b.Caissons && (st.Cap < 1 || st.Armor < 1)))
            {
                // 기중기선: 거치 중이면 놓는 케이슨 옆, 상치·피복 중이면 끝에서 진행한 만큼
                int k = st.Setting > 0 ? st.CaissonsSet : Math.Min(b.Caissons - 1, (int)(Math.Max(st.Cap, st.Armor) * b.Caissons));
                double sc = b.Extension - (k + 0.5) * b.CaissonLength;
                Barge(hull, b, sc, sea + 8.0, 45.0, 22.0);
                Vector3 foot = P(b, sc, sea + 8.0, 3.0), tip = P(b, sc, hw - 4.0, 38.0);
                crane.Hexa(Beam(foot, tip, 2.2f));
                crane.Hexa(Box(b, sc - 4.0, sc + 4.0, sea + 12.0, sea + 18.0, 2.0, 12.0));   // 기관실
            }
            Put("Hull", hull, new Color(0.55f, 0.22f, 0.18f));
            Put("Crane", crane, new Color(0.95f, 0.75f, 0.20f));
            Put("Load", load, new Color(0.55f, 0.50f, 0.42f));
        }

        /// <summary>축 위 sc를 가운데로, 축에서 v0부터 바다 쪽으로 폭 width, 길이 length의 바지선 (물 위 2 m, 아래 1 m)</summary>
        private void Barge(MeshData m, BreakwaterSpec b, double sc, double v0, double length, double width) =>
            m.Hexa(Box(b, sc - length / 2, sc + length / 2, v0, v0 + width, -1.0, 2.0));

        /// <summary>두 점을 잇는 굵기 w의 각진 막대 (기중기 붐)</summary>
        private static Vector3[] Beam(Vector3 a, Vector3 c, float w)
        {
            Vector3 d = (c - a).normalized;
            Vector3 side = Vector3.Cross(d, Vector3.up).normalized * (w / 2f);
            Vector3 up = Vector3.Cross(side, d).normalized * (w / 2f);
            return new[] { a - side - up, a + side - up, c + side - up, c - side - up, a - side + up, a + side + up, c + side + up, c - side + up };
        }

        /// <summary>축 위 [a, b], 축에서 [v0, v1] (+ = 바다 쪽), 높이 [z0, z1] → 꼭짓점 8개</summary>
        private Vector3[] Box(BreakwaterSpec bw, double a, double b, double v0, double v1, double z0, double z1) => new[]
        {
            P(bw, a, v0, z0), P(bw, a, v1, z0), P(bw, b, v1, z0), P(bw, b, v0, z0),
            P(bw, a, v0, z1), P(bw, a, v1, z1), P(bw, b, v1, z1), P(bw, b, v0, z1),
        };

        private Vector3 P(BreakwaterSpec bw, double s, double v, double z)
        {
            bw.Point(s, v, out double e, out double n);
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
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "BreakwaterStage" };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.25f);
            _materials[color] = m;
            return m;
        }

        /// <summary>꼭짓점 8개(아래 0~3, 위 4~7, 같은 순서로 돎)짜리 육면체들 (TowerStage3D와 같은 방법)</summary>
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
                    bool outward = Vector3.Dot(n, (q0 + q2) / 2f - center) > 0f;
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
