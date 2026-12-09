using System;
using System.Collections.Generic;

namespace CivilTwin.Core
{
    /// <summary>
    /// HL D&I한라 새만금항 신항 방파제(연장) 축조공사 (2026-12-09, 개발자: "시간 되면 한라 것도").
    /// 지금까지의 구조물은 다 지은 것을 자료로 다시 짰지만, 이것은 **시공 중인 현장의 착공 단계 시공계획**이다 (2026.3.30 착공, 2029.3 준공 목표).
    /// 자료 출처:
    ///   [M] 해양수산부 보도자료 2026-03-29 「새만금항 신항 방파제 연장 공사 착공」(hwpx 원문 확인): 2016년 준공 기존 방파제 3.1 km를 250 m 연장,
    ///       3.30 착공, 총사업비 1,012억 원(국비 100 %, 사업기간 2021 ~ 2029), 2029.3 준공 목표, 목적 = 부두 전면 정온도 확보. 붙임 평면도: 항로·박지 DL(−)14.00
    ///   [G] 군산지방해양수산청 완공사업 「새만금 신항만 방파제(1단계) 축조공사」: 방파제 3.1 km + 비안도 어선보호시설 0.3 km, 2011.12 ~ 2016.11,
    ///       1공구 1.5 km 현대건설 외 4개사(~2015.12.14), 2공구 1.9 km 포스코건설 외 3개사(~2016.11.7), 일괄입찰, 사업비 2,883억 원.
    ///       **표준단면도**(그림): 케이슨식 혼성제 — 해저 DL(−)13.30, 기초사석 위 케이슨(바다 쪽 유수실), 케이슨 위 DL(+)6.30, 상치 콘크리트 DL(+)10.00,
    ///       마루(파라펫) DL(+)12.50, 상치 폭 10.1 m, H.W.L (+)7.410 · M.S.L (+)3.623 · App. L.L.W ±0.000, 아래 지반 심층혼합처리(As 41 ~ 99 %)
    ///   [E] 머니투데이·이데일리 등 2026-03 (HL D&I한라 528억 원 수주), 대한경제 2026-12-01 (낙찰률 70 %대 사례)
    ///   위치: OpenStreetMap man_made=breakwater 윤곽 (way 677042565)
    /// 연장부 단면은 공개되지 않아 **1단계 표준단면과 같다고 가정**한다. 케이슨 길이·작업 속도·해상 작업 가동률도 가정이고, 그래서 결과는
    /// "준공 목표를 지키려면 해상 작업 가동률이 몇 % 이상이어야 하나"(StandardSchedules.MinMarineRate)로 낸다.
    /// </summary>
    public sealed class BreakwaterSpec
    {
        public string Company = "", Name = "", TypeName = "", Sources = "";

        /// <summary>지금(1단계) 방파제 북쪽 끝 (EPSG:5186, OSM 윤곽 북쪽 두 꼭짓점의 가운데)</summary>
        public double TipEast, TipNorth;
        /// <summary>방파제 축 방향: 북쪽 끝에서 남쪽으로 가는 방위각 (도, 북 = 0, 시계 방향). OSM 윤곽 긴 변 159.1°</summary>
        public double AxisAzimuth;
        public double ExistingLength, OsmLength, Extension;

        /// <summary>케이슨 한 함의 길이 (방파제 축 방향, 가정)</summary>
        public double CaissonLength;
        public int Caissons => (int)Math.Ceiling(Extension / CaissonLength - 1e-9);

        // 표준단면 (DL m, 약최저저조위 = 0) — [G] 1단계 표준단면도에서 읽은 값
        public double SeaBed, MoundTop, CaissonTop, CapTop, Crest, HighWater, MeanSea;
        /// <summary>케이슨 폭 (단면도의 칸 5.8 + 0.4 + 4.4 + 0.4 + 4.4 m에 바깥 벽 0.4 m × 2를 더함 — 바깥 벽은 가정)</summary>
        public double CaissonWidth, CapWidth;
        /// <summary>기초사석 마운드 어깨(바다 쪽 · 항내 쪽) 폭과 비탈 기울기 1 : n (그림에서 어림, 가정)</summary>
        public double SeaBerm, HarborBerm, MoundSlope;

        // 날짜
        public DateTime ExistingStart, ExistingFirstEnd, ExistingEnd, Start, Target;

        // 작업 속도 (모두 가정) — 해상 작업은 "작업일" 단위, 달력 일수 = 작업일 ÷ 해상 작업 가동률
        public double MarineRate;
        public double PrepDays, DcmAreaPerDay, RubblePerDay, LevelingPerDay, CaissonCycleDays, SetDaysPerCaisson, FillDaysPerCaisson, CapDaysPerCaisson, ArmorWorkDays, CloseDays;

        public readonly List<(DateTime date, string text, string source)> Milestones = new List<(DateTime, string, string)>();

        // ── 단면·물량 계산 ──
        public double CaissonHeight => CaissonTop - MoundTop;
        public double MoundThickness => MoundTop - SeaBed;
        public double MoundTopWidth => SeaBerm + CaissonWidth + HarborBerm;
        public double MoundBottomWidth => MoundTopWidth + 2.0 * MoundSlope * MoundThickness;
        /// <summary>기초사석 단면적 (사다리꼴) m²/m</summary>
        public double MoundArea => (MoundTopWidth + MoundBottomWidth) / 2.0 * MoundThickness;
        public double MoundVolume => MoundArea * Extension;
        /// <summary>상치 콘크리트 단면적 (폭 × 케이슨 위 ~ 상치 위, 파라펫 뺌) m²/m</summary>
        public double CapArea => CapWidth * (CapTop - CaissonTop);
        public double CapVolume => CapArea * Extension;
        /// <summary>지반 개량 대상 면적 = 마운드 바닥 폭 × 연장 (개량률 As는 구역마다 달라 면적만 센다)</summary>
        public double DcmArea => MoundBottomWidth * Extension;
        /// <summary>케이슨 자리 고르기 면적 = 케이슨 폭 × 연장</summary>
        public double LevelingArea => CaissonWidth * Extension;

        /// <summary>DSM 높이(평균해수면 근처 = 0)로 바꿈: DL − 평균해수면</summary>
        public double ToSurface(double dl) => dl - MeanSea;

        /// <summary>축 단위 벡터 (북쪽 끝 → 남쪽) 와 그 오른쪽(서쪽 = 바다 쪽) 수직</summary>
        public void Axis(out double ue, out double un, out double ve, out double vn)
        {
            double a = AxisAzimuth * Math.PI / 180.0;
            ue = Math.Sin(a); un = Math.Cos(a);
            ve = un; vn = -ue;   // 축을 오른쪽으로 90° 돌림: 남남동 축이면 서남서 = 바다 쪽
        }

        /// <summary>측점 s (새 북쪽 끝 = 0, 지금 끝 = Extension, 남쪽 끝 = Extension + ExistingLength), 축에서 v (+ = 바다 쪽) → EPSG:5186</summary>
        public void Point(double s, double v, out double e, out double n)
        {
            Axis(out double ue, out double un, out double ve, out double vn);
            double d = s - Extension;
            e = TipEast + ue * d + ve * v;
            n = TipNorth + un * d + vn * v;
        }
    }

    public static class BreakwaterStructures
    {
        /// <summary>
        /// 서해 앞바다 유의파고 1 m 미만 비율 (%), 1 ~ 12월, 최근 10년(2016 ~ 2025, 12월만 2015 ~ 2024) 관측.
        /// 출처: 기상청 「해양 기상·기후정보」 2026년 1 ~ 11월호의 "해역별 평균 유의파고 분포" (PDF 글자로 확인, 2026-12-09).
        /// 서해 앞바다 해역에 군산·부안·비안도 부이가 들어간다. 새만금 한 점의 값이 아니라 해역 전체 값이다.
        /// </summary>
        public static readonly double[] WestSeaCalmShare = { 81.7, 82.3, 89.4, 95.6, 97.7, 98.8, 97.9, 96.8, 96.9, 90.9, 82.7, 78.8 };

        public static double WestSeaCalmMean
        {
            get { double t = 0; foreach (double v in WestSeaCalmShare) t += v; return t / WestSeaCalmShare.Length; }
        }

        public const string SaemangeumFile = "halla_saemangeum_newport.asc";

        public static readonly BreakwaterSpec Saemangeum = Build();

        public static BreakwaterSpec Find(string siteFile) => siteFile == SaemangeumFile ? Saemangeum : null;

        private static BreakwaterSpec Build()
        {
            var b = new BreakwaterSpec
            {
                Company = "HL D&I한라",
                Name = "새만금항 신항 방파제 연장",
                TypeName = "케이슨식 혼성제 250 m, 시공 중",
                Sources = "[M] 해양수산부 보도자료 2026-03-29 (붙임 평면도), [G] 군산지방해양수산청 「새만금 신항만 방파제(1단계) 축조공사」 개요·표준단면도, [E] 머니투데이·이데일리 2026-03 (한라 528억 원 수주) / 위치: OpenStreetMap (ODbL)",
                // OSM way 677042565 북쪽 꼭짓점 (126.433784, 35.781992)·(126.434154, 35.781693) → EPSG:5186 (148807.47, 354003.05)·(148840.73, 353969.68)
                TipEast = 148824.10, TipNorth = 353986.36,
                AxisAzimuth = 159.1,
                ExistingLength = 3100.0, OsmLength = 2009.3, Extension = 250.0,
                CaissonLength = 20.0,
                SeaBed = -13.3, MoundTop = -10.0, CaissonTop = 6.3, CapTop = 10.0, Crest = 12.5, HighWater = 7.41, MeanSea = 3.623,
                CaissonWidth = 16.2, CapWidth = 10.1,
                SeaBerm = 5.0, HarborBerm = 3.5, MoundSlope = 2.0,
                ExistingStart = new DateTime(2011, 12, 28), ExistingFirstEnd = new DateTime(2015, 12, 14), ExistingEnd = new DateTime(2016, 11, 7),
                Start = new DateTime(2026, 3, 30), Target = new DateTime(2029, 3, 1),
                MarineRate = 0.55,
                PrepDays = 120, DcmAreaPerDay = 50, RubblePerDay = 600, LevelingPerDay = 100,
                CaissonCycleDays = 20, SetDaysPerCaisson = 1, FillDaysPerCaisson = 2, CapDaysPerCaisson = 5, ArmorWorkDays = 60, CloseDays = 30,
            };
            b.Milestones.Add((b.ExistingStart, "1단계 방파제 3.1 km 착공 (일괄입찰)", "[G]"));
            b.Milestones.Add((b.ExistingFirstEnd, "1단계 1공구 1.5 km 준공 (현대건설 외 4개사)", "[G]"));
            b.Milestones.Add((b.ExistingEnd, "1단계 2공구 1.9 km 준공 (포스코건설 외 3개사, 비안도 0.3 km 포함)", "[G]"));
            b.Milestones.Add((b.Start, "연장 250 m 착공 (HL D&I한라)", "[M] 3.30, [E]"));
            b.Milestones.Add((b.Target, "준공 목표", "[M] 2029.3 (달만, 1일로)"));
            return b;
        }
    }
}
