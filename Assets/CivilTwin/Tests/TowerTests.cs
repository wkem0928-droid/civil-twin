using System;
using System.Linq;
using CivilTwin.Core;
using NUnit.Framework;

namespace CivilTwin.Tests
{
    /// <summary>
    /// 쌍용건설 마리나베이샌즈 호텔 (2026-12-09). 손계산 (Python으로 따로 계산):
    ///   골조: 착공 2008.1.8(= 상량 2009.7.8 − 18개월) ~ 23층 연결 2009.3.1 = 418일 ÷ 23층 = 18.17일/층
    ///         23층 연결 ~ 상량 2009.7.8 = 129일 ÷ 32층 = 4.03일/층 (기사 3~4일과 맞음), 전체 547일 ÷ 55층 = 9.95일/층
    ///         55층을 모두 3일·4일로 지으면 165·220일
    ///   스카이파크: 200 m ÷ 15 m/시간 = 13.3시간, 14조각 × (1 + 5일) = 84일 = 12.0주 (자료 13주 = 91일)
    ///         무게 6 × 400 + 2 × 700 + 6 × 200 = 5,000 t, 인양 시작 = 2009.12.31 − 91일 = 2009.10.1
    ///   공정: 작업 일수 129 · 418 · 129 · 85 · 91 · 365 · 60 → 주공정 두 줄 모두 912일 = 2007.9.1 + 912 = 2010.3.1 (준공)
    ///   OSM: 스카이파크 축 337.84 m (Arup 340 m), 동 중심의 축 위 거리 43.26 · 157.99 · 268.77 m, 캔틸레버 시작 337.84 − 66.5 = 271.34 m
    /// </summary>
    public class TowerTests
    {
        private static TowerSpec T => TowerStructures.MarinaBaySands;

        [Test]
        public void 층당_일수_역산()
        {
            Assert.AreEqual(new DateTime(2008, 1, 8), T.TopOut.AddMonths(-18));
            Assert.AreEqual(new DateTime(2008, 1, 8), T.FrameStart);
            Assert.AreEqual(18.17391, StandardSchedules.LowerCycle(T), 1e-4);
            Assert.AreEqual(4.03125, StandardSchedules.UpperCycle(T), 1e-9);
            // 경사 구간이 더 쓴 날 (상한): (418/23 − 129/32) × 23 = 418 − 23 × 4.03125 = 418 − 92.71875 = 325.28125일
            Assert.AreEqual(325.28125, StandardSchedules.InclineExtraDays(T), 1e-6);
            // 골조 547일 중 아래쪽 418일 = 76.4 % (층수로는 23/55 = 41.8 %)
            Assert.AreEqual(418.0 / 547.0, StandardSchedules.LowerShareOfFraming(T), 1e-9);
            Assert.AreEqual(9.94545, StandardSchedules.AverageCycle(T), 1e-4);
            Assert.AreEqual(165.0, StandardSchedules.FramingDaysAt(T, 3.0), 1e-9);
            Assert.AreEqual(220.0, StandardSchedules.FramingDaysAt(T, 4.0), 1e-9);
            // 위쪽 표준층 속도가 기사 범위(3~4일) 가까이, 아래쪽은 그 4배 이상
            Assert.Less(StandardSchedules.UpperCycle(T), 4.1);
            Assert.Greater(StandardSchedules.LowerCycle(T), 4 * StandardSchedules.UpperCycle(T));
        }

        [Test]
        public void 스카이파크_인양_검산()
        {
            Assert.AreEqual(14, T.Segments.Count);
            Assert.AreEqual(6, T.Segments.Count(g => g.Kind == "브리지 트러스"));
            Assert.AreEqual(2, T.Segments.Count(g => g.Kind == "박스 거더"));
            Assert.AreEqual(6, T.Segments.Count(g => g.Kind == "캔틸레버"));
            Assert.AreEqual(5000.0, T.TotalSegmentTons, 1e-9);
            Assert.AreEqual(13.3333, StandardSchedules.LiftHours(T), 1e-4);
            Assert.AreEqual(84.0, StandardSchedules.LiftDays(T), 1e-9);
            Assert.AreEqual(new DateTime(2009, 10, 1), T.LiftStart);
        }

        [Test]
        public void OSM_위치와_공개_치수()
        {
            Assert.AreEqual(337.837, T.AxisLength, 0.01);
            Assert.AreEqual(340.0, T.AxisLength, 3.0);          // Arup 340 m와 1 % 안
            Assert.AreEqual(43.262, T.TowerStation(0), 0.01);
            Assert.AreEqual(157.991, T.TowerStation(1), 0.01);
            Assert.AreEqual(268.766, T.TowerStation(2), 0.01);
            Assert.AreEqual(271.337, T.Segments.Last(g => g.Kind == "박스 거더").To, 0.01);   // 캔틸레버 시작
            Assert.AreEqual(T.AxisLength, T.Segments.Last().To, 1e-6);                      // 캔틸레버 끝 = 북쪽 끝
            T.FromAxis(100.0, 5.0, out double e, out double n);
            T.ToAxis(e, n, out double s, out double v);
            Assert.AreEqual(100.0, s, 1e-6);
            Assert.AreEqual(5.0, v, 1e-6);
        }

        [Test]
        public void 층_높이와_벌어진_폭()
        {
            Assert.AreEqual(0.0, T.FloorHeight(0), 1e-9);
            Assert.AreEqual(70.0, T.FloorHeight(23), 1e-9);
            Assert.AreEqual(191.0, T.FloorHeight(55), 1e-9);
            Assert.AreEqual(70.0 + 121.0 * 16 / 32, T.FloorHeight(39), 1e-9);
            HotelTower t1 = T.Towers[0];
            Assert.AreEqual(40.0, T.Gap(t1, 0), 1e-9);
            Assert.AreEqual(10.0, T.Gap(t1, 35), 1e-9);        // 40 × (1 − 0.5)²
            Assert.AreEqual(0.0, T.Gap(t1, 70), 1e-9);
            Assert.IsFalse(T.Towers[2].Inclined);               // 3동은 가설 없음 (Arup)
        }

        [Test]
        public void 공정과_주공정()
        {
            ConstructionSchedule s = ScheduleCatalog.Find(TowerStructures.MarinaBaySandsFile);
            Assert.AreEqual(StructureKind.Tower, s.Kind);
            double[] days = s.Works.Select(w => w.Days).ToArray();
            CollectionAssert.AreEqual(new[] { 129.0, 418, 129, 85, 91, 365, 60 }, days);
            CpmResult r = s.Logic();
            Assert.AreEqual(912.0, r.ProjectDuration, 1e-9);
            Assert.AreEqual(s.Completion, s.ProjectStart.AddDays(r.ProjectDuration));
            Assert.IsTrue(r.Critical[1] && r.Critical[2] && r.Critical[4]);   // 골조 → 인양
            Assert.IsTrue(r.Critical[5]);                                      // 마감도 같은 길이 (가정 날짜라 동점)
            Assert.AreEqual(10, s.Steps.Count);
            Assert.AreEqual(new DateTime(2008, 8, 4), s.Steps[2].Date);       // 하부 골조 한가운데 (418 ÷ 2 = 209일)
            Assert.IsInstanceOf<TowerReportPart>(ScheduleCatalog.ReportPart(s));
            string md = ConstructionReport.Markdown(s, null, "시험", ScheduleCatalog.ReportPart(s));
            StringAssert.Contains("고층 건물 시공계획 보고서", md);
            StringAssert.Contains("**18.2**", md);
            StringAssert.Contains("**4.0**", md);
            StringAssert.Contains("**5,000**", md);
            StringAssert.Contains("**325일**", md);   // 경사 구간이 더 쓴 날
            StringAssert.Contains("**76 %**", md);    // 층수 42 % 구간이 골조 기간의 76 %
        }

        [Test]
        public void 그날_다_된_부분()
        {
            ConstructionSchedule s = ScheduleCatalog.Find(TowerStructures.MarinaBaySandsFile);
            TowerState a = TowerProgress.At(T, s, T.FrameStart);
            Assert.AreEqual(0.0, a.Floors, 1e-9);
            TowerState join = TowerProgress.At(T, s, T.JoinDate);
            Assert.AreEqual(23.0, join.Floors, 1e-9);
            CollectionAssert.AreEqual(new[] { 8, 14, 20 }, join.Struts);
            TowerState top = TowerProgress.At(T, s, T.TopOut);
            Assert.AreEqual(55.0, top.Floors, 1e-9);
            Assert.IsEmpty(top.Struts);                                        // 상량 때 뜯음 (가정)
            Assert.AreEqual(0, top.LiftedSegments);
            TowerState mid = TowerProgress.At(T, s, new DateTime(2009, 11, 16));   // 인양 46일째: 46 ÷ 91 × 14 = 7.08
            Assert.AreEqual(7, mid.LiftedSegments);
            Assert.AreEqual(0.077, mid.LiftingFraction, 0.001);
            Assert.AreEqual(14, TowerProgress.At(T, s, T.LiftEnd).LiftedSegments);
            Assert.AreEqual(1.0, TowerProgress.At(T, s, T.LiftStart).TopFrames, 1e-9);
        }
    }
}
