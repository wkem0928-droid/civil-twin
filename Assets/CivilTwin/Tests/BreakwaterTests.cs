using System;
using System.Linq;
using CivilTwin.Core;
using NUnit.Framework;

namespace CivilTwin.Tests
{
    /// <summary>
    /// HL D&I한라 새만금항 신항 방파제 연장 (2026-12-09). 손계산 (Python으로 따로 계산):
    ///   단면 ([G] 1단계 표준단면): 케이슨 높이 6.3 − (−10.0) = 16.3 m, 마운드 두께 −10.0 − (−13.3) = 3.3 m
    ///         마운드 위 폭 5.0 + 16.2 + 3.5 = 24.7 m, 바닥 폭 24.7 + 2 × 2 × 3.3 = 37.9 m, 단면 (24.7 + 37.9) ÷ 2 × 3.3 = 103.29 m²/m → × 250 = 25,822.5 m³
    ///         상치 10.1 × (10.0 − 6.3) = 37.37 m²/m → 9,342.5 m³, 케이슨 250 ÷ 20 = 12.5 → 13함
    ///   작업일: 지반 개량 37.9 × 250 = 9,475 m² ÷ 50 = 189.5, 사석 25,822.5 ÷ 600 + 16.2 × 250 ÷ 100 = 43.04 + 40.5 = 83.54,
    ///         거치 13 × 3 = 39, 상치 13 × 5 = 65, 피복 60
    ///   가동률 0.55 → 달력 일수 올림: 345 · 152 · 71 · 119 · 110, 준비 120, 제작 13 × 20 = 260, 마무리 30
    ///         CPM: 120 → 465 → 617 → (제작 380) → 688 → 807 / 798 → 837일 = 2026.3.30 + 837 = 2028.7.14, 목표 2029.3.1(1,067일)까지 230일
    ///         제작 여유 617 − 380 = 237일, 피복 여유 807 − 798 = 9일
    ///   가동률 0.40 → 1,094일 (27일 늦음), 0.45 → 990, 0.50 → 905, 0.60 → 780, 0.70 → 690
    ///   목표를 지키는 가장 낮은 가동률 (이분법): 0.4115 (올림 무시 손계산 377.04 ÷ 917 = 0.4112)
    /// </summary>
    public class BreakwaterTests
    {
        private static BreakwaterSpec B => BreakwaterStructures.Saemangeum;

        [Test]
        public void 단면과_물량()
        {
            Assert.AreEqual(16.3, B.CaissonHeight, 1e-9);
            Assert.AreEqual(3.3, B.MoundThickness, 1e-9);
            Assert.AreEqual(24.7, B.MoundTopWidth, 1e-9);
            Assert.AreEqual(37.9, B.MoundBottomWidth, 1e-9);
            Assert.AreEqual(103.29, B.MoundArea, 1e-9);
            Assert.AreEqual(25822.5, B.MoundVolume, 1e-6);
            Assert.AreEqual(37.37, B.CapArea, 1e-9);
            Assert.AreEqual(9342.5, B.CapVolume, 1e-6);
            Assert.AreEqual(9475.0, B.DcmArea, 1e-6);
            Assert.AreEqual(13, B.Caissons);
            // 케이슨 위(+6.3)가 고조위(+7.41)보다 낮다 → 상치가 필요한 이유
            Assert.Less(B.CaissonTop, B.HighWater);
            Assert.Greater(B.Crest, B.HighWater);
        }

        [Test]
        public void 작업일과_달력일()
        {
            Assert.AreEqual(189.5, StandardSchedules.DcmWorkDays(B), 1e-9);
            Assert.AreEqual(83.5375, StandardSchedules.MoundWorkDays(B), 1e-9);
            Assert.AreEqual(39, StandardSchedules.SetWorkDays(B), 1e-9);
            Assert.AreEqual(65, StandardSchedules.CapWorkDays(B), 1e-9);
            Assert.AreEqual(260, StandardSchedules.CaissonMakeDays(B), 1e-9);
            CollectionAssert.AreEqual(new[] { 120, 345, 152, 260, 71, 119, 110, 30 }, StandardSchedules.BreakwaterDurations(B, 0.55));
            StandardSchedules.BreakwaterLogic(B, 0.55, out int[] es, out int[] ef);
            CollectionAssert.AreEqual(new[] { 0, 120, 465, 120, 617, 688, 688, 807 }, es);
            CollectionAssert.AreEqual(new[] { 120, 465, 617, 380, 688, 807, 798, 837 }, ef);
        }

        [Test]
        public void 가동률별_준공과_경계값()
        {
            Assert.AreEqual(1067, (B.Target - B.Start).TotalDays, 1e-9);
            Assert.AreEqual(1094, StandardSchedules.BreakwaterFinishDay(B, 0.40));
            Assert.AreEqual(990, StandardSchedules.BreakwaterFinishDay(B, 0.45));
            Assert.AreEqual(905, StandardSchedules.BreakwaterFinishDay(B, 0.50));   // 189.5 ÷ 0.5 = 379 (딱 떨어짐, 올림 없음)
            Assert.AreEqual(780, StandardSchedules.BreakwaterFinishDay(B, 0.60));
            Assert.AreEqual(690, StandardSchedules.BreakwaterFinishDay(B, 0.70));
            double r = StandardSchedules.MinMarineRate(B);
            Assert.AreEqual(0.4115, r, 1e-3);
            Assert.LessOrEqual(StandardSchedules.BreakwaterFinishDay(B, r), 1067);
            Assert.Greater(StandardSchedules.BreakwaterFinishDay(B, r - 0.001), 1067);
        }

        [Test]
        public void 대안_어디에_장비를_더_넣나()
        {
            // 손계산: 개량선 2척 → 189.5 ÷ 2 ÷ 0.55 = 172.3 → 173일 (345 − 173 = 172일 줆) → 837 − 172 = 665
            //         제작 2라인 → 올림(13 ÷ 2) × 20 = 140일, 여유 안이라 837 그대로
            //         겹치기 → 거치 시작 465 + 76 = 541, 끝 = max(541 + 71, 617 + 6) = 623 → 623 + 119 + 30 = 772
            //         2척 + 겹치기 → 사석 293 ~ 445, 거치 시작 max(380, 293 + 76) = 380 (제작 끝과 같음), 끝 max(451, 451) = 451 → 600
            BreakwaterPlan[] p = StandardSchedules.BreakwaterPlans;
            Assert.AreEqual(5, p.Length);
            CollectionAssert.AreEqual(new[] { 837, 665, 837, 772, 600 }, p.Select(x => StandardSchedules.BreakwaterFinishDay(B, 0.55, x)).ToArray());
            CollectionAssert.AreEqual(new[] { 120, 173, 152, 140, 71, 119, 110, 30 }, StandardSchedules.BreakwaterDurations(B, 0.55, new BreakwaterPlan { DcmBarges = 2, CaissonLines = 2 }));
            StandardSchedules.BreakwaterLogic(B, 0.55, out int[] es, out int[] ef, p[4]);
            Assert.AreEqual(380, es[4]); Assert.AreEqual(380, ef[3]);   // 제작이 주공정에 붙는다
            Assert.AreEqual(451, ef[4]);
            double[] r = p.Select(x => StandardSchedules.MinMarineRate(B, x)).ToArray();
            Assert.AreEqual(0.4115, r[0], 1e-3); Assert.AreEqual(0.3083, r[1], 1e-3); Assert.AreEqual(r[0], r[2], 1e-12);
            Assert.AreEqual(0.3729, r[3], 1e-3); Assert.AreEqual(0.2692, r[4], 1e-3);
            // 기본 대안은 대안 없이 계산한 것과 같다
            Assert.AreEqual(StandardSchedules.BreakwaterFinishDay(B, 0.47), StandardSchedules.BreakwaterFinishDay(B, 0.47, p[0]));
            string md = ConstructionReport.Markdown(ScheduleCatalog.Find(BreakwaterStructures.SaemangeumFile), null, "시험",
                ScheduleCatalog.ReportPart(ScheduleCatalog.Find(BreakwaterStructures.SaemangeumFile)));
            StringAssert.Contains("| 지반 개량선 2척 | 665일 (2028.1.24) | **−172일** | 30.8 % |", md);
            StringAssert.Contains("| 케이슨 제작 2라인 | 837일 (2028.7.14) | 0 (효과 없음) |", md);
            StringAssert.Contains("| 기본 (개량선 1척, 제작 1라인) | 837일 (2028.7.14) | 기준 |", md);
            StringAssert.Contains("제작에 여유가 없다", md);
            StringAssert.Contains("케이슨 거치(2027.12.7 ~ 2028.2.16)가 **겨울(12 ~ 2월)**에 걸린다", md);
        }

        [Test]
        public void 계절_반영_기상청_파고_통계()
        {
            // 손계산: 12달 평균 1,089.5 ÷ 12 = 90.79 %. 12월 가동률 0.55 × 78.8 ÷ 90.79 = 47.7 %, 6월 0.55 × 98.8 ÷ 90.79 = 59.9 %
            Assert.AreEqual(90.7917, BreakwaterStructures.WestSeaCalmMean, 1e-4);
            Assert.AreEqual(0.4774, 0.55 * BreakwaterStructures.WestSeaCalmShare[11] / BreakwaterStructures.WestSeaCalmMean, 1e-4);
            // 평균에 가까운 달은 한 값과 같다: 10월(90.9 %)에 10 작업일 → 10 ÷ 0.5507 = 18.2 → 19일 (한 값도 19일)
            Assert.AreEqual(19, StandardSchedules.SeasonalMarineDays(10, 0.55, new DateTime(2026, 10, 1)));
            Assert.AreEqual(19, StandardSchedules.MarineDays(10, 0.55));
            // 겨울은 느리다: 39 작업일을 12월 1일부터 → 12월 31 × 0.4774 = 14.80, 1월 31 × 0.4949 = 15.34 (합 30.14), 남은 8.86 ÷ 2월 0.4986 = 17.8 → 18일 → 31 + 31 + 18 = 80일 (한 값이면 71일)
            Assert.AreEqual(80, StandardSchedules.SeasonalMarineDays(39, 0.55, new DateTime(2027, 12, 1)));
            StandardSchedules.BreakwaterLogic(B, 0.55, out int[] es, out int[] ef, StandardSchedules.SeasonalPlan);
            CollectionAssert.AreEqual(new[] { 0, 120, 466, 120, 616, 696, 696, 810 }, es);
            Assert.AreEqual(840, ef[7]);           // 한 값 837일과 3일 차이
            Assert.AreEqual(80, ef[4] - es[4]);    // 거치 71 → 80일
            Assert.AreEqual(0.4141, StandardSchedules.MinMarineRate(B, StandardSchedules.SeasonalPlan), 1e-3);
            string md = ConstructionReport.Markdown(ScheduleCatalog.Find(BreakwaterStructures.SaemangeumFile), null, "시험",
                ScheduleCatalog.ReportPart(ScheduleCatalog.Find(BreakwaterStructures.SaemangeumFile)));
            StringAssert.Contains("| 파고 1 m 미만 (서해 앞바다) | 81.7 | 82.3 |", md);
            StringAssert.Contains("논리 준공 837일 → **840일** (+3일)", md);
            StringAssert.Contains("**케이슨 거치는 71일 → 80일**", md);
        }

        [Test]
        public void 공정표_CPM과_주공정()
        {
            ConstructionSchedule s = ScheduleCatalog.Find(BreakwaterStructures.SaemangeumFile);
            Assert.IsNotNull(s);
            Assert.AreEqual(StructureKind.Breakwater, s.Kind);
            Assert.IsTrue(s.Planned);
            Assert.AreEqual(8, s.Works.Count);
            Assert.AreEqual(new DateTime(2027, 4, 14), s.Works[3].Finish);   // 케이슨 제작 끝
            Assert.AreEqual(new DateTime(2027, 12, 7), s.Works[4].Start);    // 첫 거치
            CpmResult r = s.Logic();
            Assert.AreEqual(837, r.ProjectDuration, 1e-9);
            Assert.AreEqual(230, s.Day(s.Completion) - r.ProjectDuration, 1e-9);   // 목표까지 여유
            Assert.AreEqual(237, r.TotalFloat[3], 1e-9);   // 케이슨 제작은 주공정이 아니다
            Assert.AreEqual(9, r.TotalFloat[6], 1e-9);     // 피복석
            foreach (int i in new[] { 0, 1, 2, 4, 5, 7 }) Assert.AreEqual(0, r.TotalFloat[i], 1e-9, s.Works[i].Name);
            Assert.AreEqual(9, s.Steps.Count);
            Assert.AreEqual(new DateTime(2028, 7, 14), s.Steps[7].Date);
        }

        [Test]
        public void 보고서_방파제_절()
        {
            ConstructionSchedule s = ScheduleCatalog.Find(BreakwaterStructures.SaemangeumFile);
            Assert.IsInstanceOf<BreakwaterReportPart>(ScheduleCatalog.ReportPart(s));
            string md = ConstructionReport.Markdown(s, null, "시험", ScheduleCatalog.ReportPart(s));
            StringAssert.Contains("방파제 시공계획 보고서", md);
            StringAssert.Contains("착공 ~ 준공 목표", md);
            StringAssert.Contains("| 목표까지 여유 | 230일", md);
            StringAssert.Contains("**13함**", md);
            StringAssert.Contains("**25,823 m³**", md);
            StringAssert.Contains("가장 낮은 가동률 = 41.2 %", md);
            StringAssert.Contains("시공 중인 현장의 계획이라", md);
            StringAssert.Contains("여유 237일", md);
            StringAssert.Contains("**27일 늦음**", md);
        }

        [Test]
        public void 날짜별_상태()
        {
            ConstructionSchedule s = ScheduleCatalog.Find(BreakwaterStructures.SaemangeumFile);
            BreakwaterState a = BreakwaterProgress.At(B, s, B.Start);
            Assert.AreEqual(0, a.CaissonsMade); Assert.AreEqual(0, a.CaissonsSet);
            BreakwaterState mid = BreakwaterProgress.At(B, s, new DateTime(2027, 4, 14));   // 제작 끝 = 13함, 아직 거치 전
            Assert.AreEqual(13, mid.CaissonsMade); Assert.AreEqual(0, mid.CaissonsSet);
            Assert.Greater(mid.Dcm, 0.7); Assert.AreEqual(0, mid.Mound);
            BreakwaterState end = BreakwaterProgress.At(B, s, B.Target);
            Assert.AreEqual(13, end.CaissonsSet); Assert.AreEqual(1, end.Cap); Assert.AreEqual(1, end.Armor);
        }

        [Test]
        public void 위치_축과_측점()
        {
            // 새 북쪽 끝 = 지금 끝에서 축 반대(북북서)로 250 m
            B.Point(B.Extension, 0, out double e0, out double n0);
            Assert.AreEqual(B.TipEast, e0, 1e-9); Assert.AreEqual(B.TipNorth, n0, 1e-9);
            B.Point(0, 0, out double e1, out double n1);
            Assert.AreEqual(250.0, Math.Sqrt((e1 - e0) * (e1 - e0) + (n1 - n0) * (n1 - n0)), 1e-6);
            Assert.Greater(n1, n0);   // 북쪽으로
            B.Point(B.Extension, 10, out double ev, out _);
            Assert.Less(ev, e0);      // v + = 서쪽(바다 쪽)
            Assert.AreEqual(-3.623 + 12.5, B.ToSurface(12.5), 1e-9);
        }
    }
}
