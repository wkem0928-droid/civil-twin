using System;
using System.Collections.Generic;

namespace CivilTwin.Core
{
    /// <summary>호텔 한 동 (위치는 OpenStreetMap 윤곽의 중심, 모양은 그림용)</summary>
    public sealed class HotelTower
    {
        public string Name = "";
        /// <summary>윤곽 중심 (EPSG:3414 SVY21, m)</summary>
        public double East, North;
        /// <summary>동측 동이 기울어져 있어 가설 스트럿이 필요했나 (1·2동 예, 3동은 거의 수직이라 가설 없이 — Arup)</summary>
        public bool Inclined;
        /// <summary>바닥에서 서측 동과 동측 동 사이 벌어진 폭 (m) = 아트리움 폭 (Arup: 1동 약 40, 2동 20, 3동 10 m)</summary>
        public double BaseGap;
    }

    /// <summary>스카이파크 인양 조각 하나 (Arup: 14개 주요 조각을 지상에서 조립해 들어 올림)</summary>
    public sealed class SkyParkSegment
    {
        public string Name = "", Kind = "";
        /// <summary>조각 무게 (t, Arup "approximately")</summary>
        public double Tons;
        /// <summary>스카이파크 축 위 위치 (남쪽 끝에서 잰 거리, m)와 폭 방향 몫 (0 ~ 1, 그림용)</summary>
        public double From, To, WidthFrom, WidthTo;
    }

    /// <summary>
    /// 쌍용건설 마리나베이샌즈 호텔 (싱가포르, 2026-12-09, 개발자: "쌍용은 유명한 건물도 있잖아" → 마리나베이샌즈).
    /// 지금까지의 댐·터널·교량과 달리 **고층 건물**이다. 자료 출처:
    ///   [A] Arup Journal 2012 Issue 1 (Marina Bay Sands Special Issue): 55층 3개 동, 동측이 휘어 서측과 약 20층 위에서 만남, 23층 링크 트러스,
    ///       1·2동은 포스트텐션 + 강재 스트럿 가설, 3동은 거의 수직이라 가설 없음, 아트리움 폭 1동 약 40 · 2동 20 · 3동 10 m,
    ///       스카이파크 340 m · 최대 폭 40 m · 캔틸레버 66.5 m · 전망대 지상 191 m, 14개 조각(브리지 트러스 6 × 약 400 t, 박스 거더 2 × 약 700 t,
    ///       캔틸레버 6 × 약 200 t), 시간당 15 m, 조각마다 하루 + 5일 간격, 가설 강재 포함 7,000 t 이상을 200 m 위로 13주, 철골 2009.12 말 완료,
    ///       개장 2010.4.27(부분)·6.23(공식)·스카이파크 6.24
    ///   [S] 쌍용건설 홈페이지 (Masterpiece): 높이 206 m, 경사 최대 52°, 3단 강재 스트럿(8·14·20층, 각 최대 1,050 t), 수직 포스트텐션,
    ///       23층 트랜스퍼 트러스, 지하 3층(도넛·땅콩형 D-Wall 지름 100·75 m), 준공 2010.3
    ///   [K] 한국일보 2010-06-23 (2007.9 단독 수주, 6억 8,600만 달러), 머니투데이 2009-07-08 (골조 18개월, 3~4일에 1개 층, 지상 70 m(23층) 연결),
    ///       한국일보 2009-07-08 (상량식, 지상 55층 골조), 이투데이 2011-10-28 (2009.3 23층 연결, 적정 48개월 → 27개월),
    ///       머니투데이 2010-03-23 (착공 18개월 만에 골조, 스카이파크 철골 5,000 t)
    ///   위치: OpenStreetMap (ODbL) 건물 윤곽 Tower 1·2·3, SkyPark → EPSG:3414 (gdaltransform)
    /// </summary>
    public sealed class TowerSpec
    {
        public string FileName = "", Company = "", Name = "", TypeName = "", Sources = "";
        public readonly List<HotelTower> Towers = new List<HotelTower>();
        public readonly List<SkyParkSegment> Segments = new List<SkyParkSegment>();

        /// <summary>층수, 두 동이 만나는 층과 그 높이(m), 스카이파크 바닥 높이(지상 m)</summary>
        public int Floors, JoinFloor;
        public double JoinHeight, SkyParkHeight;
        /// <summary>가설 스트럿 층과 한 단의 최대 하중 (t)</summary>
        public int[] StrutFloors = new int[0];
        public double StrutCapacityTons;
        /// <summary>스카이파크: 남쪽 끝 → 북쪽 끝 (OSM, EPSG:3414), 공개 길이·폭·캔틸레버 (m)</summary>
        public double SkyParkSouthEast, SkyParkSouthNorth, SkyParkNorthEast, SkyParkNorthNorth;
        public double SkyParkLength, SkyParkWidth, Cantilever;
        /// <summary>인양: 높이(m), 속도(m/시간), 조각 하나의 인양 일수, 다음 조각까지 간격(일), 자료의 인양 기간(주)</summary>
        public double LiftHeight, LiftSpeed, LiftDaysPerSegment, LiftIntervalDays, ReportedLiftWeeks;
        /// <summary>기사의 표준층 속도 (일/층, 3 ~ 4일)</summary>
        public double ReportedCycleMin, ReportedCycleMax;
        /// <summary>그림용: 동 하나의 스카이파크 축 방향 길이, 위쪽 폭 (m, 가정)</summary>
        public double TowerLength, TowerWidth;

        /// <summary>날짜 (자료 / 역산은 TowerStructures 주석)</summary>
        public DateTime Award, FrameStart, JoinDate, TopOut, LiftStart, LiftEnd, Completion;
        public readonly List<(DateTime date, string text, string source)> Milestones = new List<(DateTime, string, string)>();

        /// <summary>스카이파크 축 길이 (OSM 남쪽 끝 ~ 북쪽 끝 직선, m)</summary>
        public double AxisLength => Math.Sqrt(Sq(SkyParkNorthEast - SkyParkSouthEast) + Sq(SkyParkNorthNorth - SkyParkSouthNorth));

        /// <summary>축 방향 단위 벡터 (동, 북)와 그에 직각인 동쪽 방향 단위 벡터</summary>
        public void Axis(out double ue, out double un, out double ve, out double vn)
        {
            double L = AxisLength;
            ue = (SkyParkNorthEast - SkyParkSouthEast) / L;
            un = (SkyParkNorthNorth - SkyParkSouthNorth) / L;
            ve = un; vn = -ue;   // 시계 방향 90° (축이 북북동이면 동남동)
        }

        /// <summary>점 → (축 위 거리 s, 축에서 동쪽으로 떨어진 거리 v)</summary>
        public void ToAxis(double east, double north, out double s, out double v)
        {
            Axis(out double ue, out double un, out double ve, out double vn);
            double de = east - SkyParkSouthEast, dn = north - SkyParkSouthNorth;
            s = de * ue + dn * un;
            v = de * ve + dn * vn;
        }

        /// <summary>(s, v) → 점</summary>
        public void FromAxis(double s, double v, out double east, out double north)
        {
            Axis(out double ue, out double un, out double ve, out double vn);
            east = SkyParkSouthEast + s * ue + v * ve;
            north = SkyParkSouthNorth + s * un + v * vn;
        }

        /// <summary>동 i 중심의 축 위 거리 (m)</summary>
        public double TowerStation(int i)
        {
            ToAxis(Towers[i].East, Towers[i].North, out double s, out _);
            return s;
        }

        /// <summary>
        /// 층 f 바닥의 높이 (지상 m, 그림용): 23층 = 70 m(기사), 55층 위 = 스카이파크 바닥 191 m(Arup) 사이를 직선으로.
        ///   f ≤ 23: 70 × f ÷ 23,   f > 23: 70 + (191 − 70) × (f − 23) ÷ (55 − 23)
        /// </summary>
        public double FloorHeight(double f)
        {
            if (f <= 0) return 0;
            if (f <= JoinFloor) return JoinHeight * f / JoinFloor;
            return JoinHeight + (SkyParkHeight - JoinHeight) * Math.Min(f - JoinFloor, Floors - JoinFloor) / (Floors - JoinFloor);
        }

        /// <summary>
        /// 높이 z에서 서측 동과 동측 동 사이 벌어진 폭 (m, 그림용): 바닥 BaseGap에서 23층 높이까지 줄어 0이 된다.
        ///   gap(z) = BaseGap × (1 − z ÷ JoinHeight)²   (아래쪽이 더 많이 기울어진 곡선, 모양 가정)
        /// </summary>
        public double Gap(HotelTower t, double z)
        {
            if (z >= JoinHeight) return 0;
            double r = 1.0 - Math.Max(0, z) / JoinHeight;
            return t.BaseGap * r * r;
        }

        public double TotalSegmentTons
        {
            get { double s = 0; foreach (SkyParkSegment g in Segments) s += g.Tons; return s; }
        }

        private static double Sq(double v) => v * v;
    }

    public static class TowerStructures
    {
        public const string MarinaBaySandsFile = "ssangyong_marina_bay_sands.asc";

        public static readonly TowerSpec MarinaBaySands = Make();

        private static TowerSpec Make()
        {
            var t = new TowerSpec
            {
                FileName = MarinaBaySandsFile,
                Company = "쌍용건설",
                Name = "마리나베이샌즈 호텔",
                TypeName = "55층 3개 동 + 스카이파크, 동측 동 경사",
                Sources = "[A] Arup Journal 2012-1 (MBS 특집), [S] 쌍용건설 홈페이지 Masterpiece, [K] 한국일보 2009-07-08·2010-06-23, 머니투데이 2009-07-08·2010-03-23, 이투데이 2011-10-28 / 위치: OpenStreetMap (ODbL)",
                Floors = 55,
                JoinFloor = 23,
                JoinHeight = 70.0,
                SkyParkHeight = 191.0,
                StrutFloors = new[] { 8, 14, 20 },
                StrutCapacityTons = 1050.0,
                // OSM way 116800998 (SkyPark): 가장 남쪽 점과 가장 북쪽 점 (EPSG:3414)
                SkyParkSouthEast = 30979.618, SkyParkSouthNorth = 29414.494,
                SkyParkNorthEast = 31095.836, SkyParkNorthNorth = 29731.712,
                SkyParkLength = 340.0,
                SkyParkWidth = 40.0,
                Cantilever = 66.5,
                LiftHeight = 200.0,
                LiftSpeed = 15.0,
                LiftDaysPerSegment = 1.0,
                LiftIntervalDays = 5.0,
                ReportedLiftWeeks = 13.0,
                ReportedCycleMin = 3.0,
                ReportedCycleMax = 4.0,
                TowerLength = 56.0,
                TowerWidth = 32.0,
                Award = new DateTime(2007, 9, 1),
                FrameStart = new DateTime(2008, 1, 8),
                JoinDate = new DateTime(2009, 3, 1),
                TopOut = new DateTime(2009, 7, 8),
                LiftEnd = new DateTime(2009, 12, 31),
                Completion = new DateTime(2010, 3, 1),
            };
            t.LiftStart = t.LiftEnd.AddDays(-7 * t.ReportedLiftWeeks);   // 끝(2009.12 말) − 13주 = 2009.10.1 (역산)

            // OSM 윤곽 중심 (꼭짓점 평균, EPSG:3414): way 116801004, 172307472, 172307471
            t.Towers.Add(new HotelTower { Name = "1동 (남)", East = 30989.856, North = 29456.817, Inclined = true, BaseGap = 40.0 });
            t.Towers.Add(new HotelTower { Name = "2동", East = 31046.397, North = 29558.289, Inclined = true, BaseGap = 20.0 });
            t.Towers.Add(new HotelTower { Name = "3동 (북)", East = 31079.264, North = 29664.223, Inclined = false, BaseGap = 10.0 });

            // 인양 14조각: 무게는 Arup, 놓는 순서와 축 위 위치는 그림용 가정 (Arup 그림 15 "Erection sequence"는 글로 확인하지 못했다)
            double half = t.TowerLength / 2.0;
            double s1 = t.TowerStation(0), s2 = t.TowerStation(1), s3 = t.TowerStation(2);
            double tip = t.AxisLength, cantStart = tip - t.Cantilever;
            for (int bridge = 0; bridge < 2; bridge++)
            {
                double a = (bridge == 0 ? s1 : s2) + half, b = (bridge == 0 ? s2 : s3) - half;
                for (int k = 0; k < 3; k++)
                    t.Segments.Add(new SkyParkSegment { Name = (bridge == 0 ? "1~2동" : "2~3동") + " 브리지 트러스 " + (k + 1), Kind = "브리지 트러스", Tons = 400,
                        From = a, To = b, WidthFrom = k / 3.0, WidthTo = (k + 1) / 3.0 });
            }
            for (int k = 0; k < 2; k++)
                t.Segments.Add(new SkyParkSegment { Name = "3동 위 박스 거더 " + (k + 1), Kind = "박스 거더", Tons = 700,
                    From = s3 - half, To = cantStart, WidthFrom = k / 2.0, WidthTo = (k + 1) / 2.0 });
            for (int k = 0; k < 6; k++)
                t.Segments.Add(new SkyParkSegment { Name = "캔틸레버 " + (k + 1), Kind = "캔틸레버", Tons = 200,
                    From = cantStart + t.Cantilever * k / 6.0, To = cantStart + t.Cantilever * (k + 1) / 6.0, WidthFrom = 0, WidthTo = 1 });

            t.Milestones.Add((t.Award, "쌍용건설 단독 수주 (6억 8,600만 달러)", "[K] 한국일보 2010-06-23 (2006년 말이라는 기사도 있음)"));
            t.Milestones.Add((t.JoinDate, "동측 동이 23층(지상 70 m)에서 서측 동과 연결", "[K] 이투데이 2011-10-28 (달만)"));
            t.Milestones.Add((t.TopOut, "55층 골조 완료·상량식", "[K] 한국일보·머니투데이 2009-07-08"));
            t.Milestones.Add((t.LiftEnd, "스카이파크 철골 세우기 완료", "[A] \"end of December 2009\""));
            t.Milestones.Add((t.Completion, "준공", "[S] 2010.3 (달만)"));
            t.Milestones.Add((new DateTime(2010, 4, 27), "부분 개장 (카지노 포함)", "[A]"));
            t.Milestones.Add((new DateTime(2010, 6, 23), "공식 개장 (스카이파크는 6.24)", "[A]"));
            return t;
        }

        public static readonly TowerSpec[] All = { MarinaBaySands };

        public static TowerSpec Find(string fileName)
        {
            foreach (TowerSpec t in All) if (string.Equals(t.FileName, fileName, StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }
    }
}
