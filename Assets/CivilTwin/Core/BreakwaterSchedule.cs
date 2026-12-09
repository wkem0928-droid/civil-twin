using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CivilTwin.Core
{
    /// <summary>
    /// 방파제 착공 단계 시공계획 (2026-12-09, HL D&I한라 새만금항 신항 방파제 연장). 다른 구조물과 달리 **실제 날짜가 착공일과 준공 목표뿐**이라,
    /// 작업 기간은 물량 ÷ 작업 속도(가정)로 계산하고, 바다 위 작업은 해상 작업 가동률(작업할 수 있는 날의 비율, 가정)로 나눠 달력 일수로 바꾼다.
    ///   해상 작업: 지반 개량 · 기초 사석 · 케이슨 거치 · 상치 콘크리트 · 피복석    육상 작업: 준비, 케이슨 제작(제작장), 마무리
    /// 결과로 "논리 준공이 목표(2029.3)를 넘지 않는 가장 낮은 가동률"(MinMarineRate)을 낸다. 가정 숫자보다 이 판단 방법이 이 구조물의 핵심이다.
    /// </summary>
    public static partial class StandardSchedules
    {
        /// <summary>해상 작업 일수(작업일) — 작업 번호 순서: 지반 개량, 기초 사석(투하 + 고르기), 케이슨 거치·속채움, 상치 콘크리트, 피복석·근고블록</summary>
        public static double DcmWorkDays(BreakwaterSpec b) => b.DcmArea / b.DcmAreaPerDay;
        public static double MoundWorkDays(BreakwaterSpec b) => b.MoundVolume / b.RubblePerDay + b.LevelingArea / b.LevelingPerDay;
        public static double SetWorkDays(BreakwaterSpec b) => b.Caissons * (b.SetDaysPerCaisson + b.FillDaysPerCaisson);
        public static double CapWorkDays(BreakwaterSpec b) => b.Caissons * b.CapDaysPerCaisson;
        public static double CaissonMakeDays(BreakwaterSpec b) => b.Caissons * b.CaissonCycleDays;

        /// <summary>해상 작업 달력 일수 = 올림(작업일 ÷ 가동률)</summary>
        public static int MarineDays(double workDays, double rate) => (int)Math.Ceiling(workDays / rate - 1e-9);

        /// <summary>작업 8개의 기간(달력 일)과 선행 — 가동률 rate로</summary>
        public static int[] BreakwaterDurations(BreakwaterSpec b, double rate, BreakwaterPlan plan = null) => new[]
        {
            (int)b.PrepDays,
            MarineDays(DcmWorkDays(b) / (plan?.DcmBarges ?? 1), rate),
            MarineDays(MoundWorkDays(b), rate),
            (int)Math.Round(Math.Ceiling(b.Caissons / (double)(plan?.CaissonLines ?? 1)) * b.CaissonCycleDays),
            MarineDays(SetWorkDays(b), rate),
            MarineDays(CapWorkDays(b), rate),
            MarineDays(b.ArmorWorkDays, rate),
            (int)b.CloseDays,
        };

        public static readonly int[][] BreakwaterPredecessors =
        {
            new int[0], new[] { 0 }, new[] { 1 }, new[] { 0 }, new[] { 2, 3 }, new[] { 4 }, new[] { 4 }, new[] { 5, 6 },
        };

        /// <summary>가동률 rate일 때 가장 빠른 시작·끝 (착공 = 0일)</summary>
        public static void BreakwaterLogic(BreakwaterSpec b, double rate, out int[] es, out int[] ef, BreakwaterPlan plan = null)
        {
            int[] d = BreakwaterDurations(b, rate, plan);
            double[] work = { 0, DcmWorkDays(b) / (plan?.DcmBarges ?? 1), MoundWorkDays(b), 0, SetWorkDays(b), CapWorkDays(b), b.ArmorWorkDays, 0 };
            es = new int[d.Length]; ef = new int[d.Length];
            for (int i = 0; i < d.Length; i++)
            {
                foreach (int p in BreakwaterPredecessors[i]) es[i] = Math.Max(es[i], ef[p]);
                bool overlap = i == 4 && plan != null && plan.Overlap;
                // 겹치기 (SS 관계, 가정): 사석이 반 끝나면 거치 시작
                if (overlap) es[4] = Math.Max(ef[3], es[2] + (int)Math.Ceiling(d[2] / 2.0));
                // 계절 반영: 해상 작업은 시작하는 날부터 달마다 다른 가동률로 작업일을 채운다
                if (plan != null && plan.Seasonal && work[i] > 0) d[i] = SeasonalMarineDays(work[i], rate, b.Start.AddDays(es[i]));
                ef[i] = es[i] + d[i];
                // 다만 마지막 케이슨은 사석이 다 끝난 뒤 한 함 몫(거치 기간 ÷ 함 수)이 지나야 놓는다
                if (overlap) ef[4] = Math.Max(ef[4], ef[2] + (int)Math.Ceiling(d[4] / (double)b.Caissons));
            }
        }

        /// <summary>
        /// 계절 반영 달력 일수 (2026-12-09): 그달의 가동률 = 1년 평균 가동률 × (그달 서해 앞바다 파고 1 m 미만 비율 ÷ 12달 평균).
        /// 1년 평균은 그대로 두고 "언제 쉬운가"만 기상청 10년 통계로 나눈다. 하루씩 더해 작업일을 채우는 날을 센다.
        /// 손계산 (55 %): 12월 47.7 %, 6월 59.9 %. 거치 39 작업일을 2027.12.7부터 → 80일 (한 값이면 71일).
        /// </summary>
        public static int SeasonalMarineDays(double workDays, double meanRate, DateTime start)
        {
            double mean = BreakwaterStructures.WestSeaCalmMean, done = 0;
            int days = 0;
            while (done < workDays - 1e-9)
            {
                done += meanRate * BreakwaterStructures.WestSeaCalmShare[start.AddDays(days).Month - 1] / mean;
                days++;
            }
            return days;
        }

        public static int BreakwaterFinishDay(BreakwaterSpec b, double rate, BreakwaterPlan plan = null)
        {
            BreakwaterLogic(b, rate, out _, out int[] ef, plan);
            return ef[ef.Length - 1];
        }

        /// <summary>
        /// 비교하는 대안 (2026-12-09). 손계산 (가동률 55 %): 기본 837일 · 지반 개량선 2척 665일(189.5 ÷ 2 ÷ 0.55 → 173일, 345 − 173 = 172일 줆)
        /// · 케이슨 제작 2라인 837일(제작은 여유 안이라 효과 없음) · 사석·거치 겹치기 772일 · 2척 + 겹치기 600일.
        /// 최소 가동률 41.2 · 30.8 · 41.2 · 37.3 · 26.9 %.
        /// </summary>
        public static readonly BreakwaterPlan[] BreakwaterPlans =
        {
            new BreakwaterPlan { Name = "기본 (개량선 1척, 제작 1라인)" },
            new BreakwaterPlan { Name = "지반 개량선 2척", DcmBarges = 2 },
            new BreakwaterPlan { Name = "케이슨 제작 2라인", CaissonLines = 2 },
            new BreakwaterPlan { Name = "사석·거치 겹치기 (SS)", Overlap = true },
            new BreakwaterPlan { Name = "개량선 2척 + 겹치기", DcmBarges = 2, Overlap = true },
        };

        /// <summary>기본 대안에 계절(기상청 월별 파고 통계)만 넣은 것 — 손계산 840일, 최소 가동률 41.4 %</summary>
        public static readonly BreakwaterPlan SeasonalPlan = new BreakwaterPlan { Name = "계절 반영 (기상청 월별 파고)", Seasonal = true };

        /// <summary>
        /// 논리 준공이 목표일을 넘지 않는 가장 낮은 해상 작업 가동률 (이분법 60번).
        /// 새만금 (작업 속도 가정 그대로): 0.4115 → 약 41 %. 손계산: 150 + 377.04 ÷ r = 1,067 → r = 0.411 (올림 무시).
        /// </summary>
        public static double MinMarineRate(BreakwaterSpec b, BreakwaterPlan plan = null)
        {
            double target = (b.Target - b.Start).TotalDays, lo = 0.05, hi = 1.0;
            if (BreakwaterFinishDay(b, hi, plan) > target) return double.NaN;
            for (int k = 0; k < 60; k++)
            {
                double m = (lo + hi) / 2;
                if (BreakwaterFinishDay(b, m, plan) <= target) hi = m; else lo = m;
            }
            return hi;
        }

        /// <summary>방파제 착공 단계 시공계획 (작업 날짜 = 계산, 준공 = 목표일)</summary>
        public static ConstructionSchedule Breakwater(BreakwaterSpec b)
        {
            if (b == null) throw new ArgumentNullException(nameof(b));
            var s = new ConstructionSchedule
            {
                Title = b.Company + " " + b.Name + " (" + b.TypeName + ")",
                Name = b.Name,
                Kind = StructureKind.Breakwater,
                ProjectStart = b.Start,
                Completion = b.Target,
                Planned = true,
                Sources = b.Sources,
                SourceNote = "자료의 날짜는 착공 2026.3.30과 준공 목표 2029.3(1일로)뿐이다. 작업 날짜는 모두 물량 ÷ 작업 속도(가정), 해상 작업은 가동률 "
                    + (b.MarineRate * 100).ToString("0", CultureInfo.InvariantCulture) + " %(가정)로 계산한 계획이다.",
                Notes = "날씨는 기본 계획에서 해상 가동률 한 값, 계절 반영은 가동률 절에서 따로 계산했다.",
            };
            BreakwaterLogic(b, b.MarineRate, out int[] es, out int[] ef);
            string N0(double v) => v.ToString("N0", CultureInfo.InvariantCulture);
            string F1(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
            string R = (b.MarineRate * 100).ToString("0", CultureInfo.InvariantCulture) + " %";
            void Add(int i, string name, string source, string what, string why, string equip)
            {
                s.Works.Add(new ScheduleWork { Name = name, Start = b.Start.AddDays(es[i]), Finish = b.Start.AddDays(ef[i]), Predecessors = BreakwaterPredecessors[i],
                    Assumed = true, Source = source, What = what, Why = why, Equipment = equip });
            }
            Add(0, "준비·케이슨 제작장", "가정 " + N0(b.PrepDays) + "일 (착공 2026.3.30 [M] 부터)",
                "현장 사무소, 케이슨 제작장(육상 제작장 또는 플로팅 도크), 사석 채취·운반 계약, 측량 기준점을 갖춘다.",
                "바다 위 작업은 장비와 재료가 한꺼번에 준비돼야 시작할 수 있다. 케이슨은 육상에서 만들어 띄워 옮긴다.",
                "크레인, 거푸집, 배치 플랜트, 측량선");
            Add(1, "지반 개량 (심층혼합처리)", "면적 " + N0(b.DcmArea) + " m² ÷ " + N0(b.DcmAreaPerDay) + " m²/작업일(가정) = " + F1(DcmWorkDays(b)) + " 작업일 ÷ 가동률 " + R,
                "해저 연약층에 시멘트를 섞어 기둥처럼 굳힌다 (1단계 표준단면: 개량률 As 41 ~ 99 % [G]). 대상 = 마운드 바닥 폭 " + F1(b.MoundBottomWidth) + " m × " + N0(b.Extension) + " m.",
                "해저가 실트질 퇴적층이라 그대로 케이슨을 올리면 가라앉거나 미끄러진다. 무게를 받을 바닥을 먼저 만든다.",
                "심층혼합처리선(DCM선), 시멘트 운반선, 예인선");
            Add(2, "기초 사석 투하·고르기", "사석 " + N0(b.MoundVolume) + " m³ ÷ " + N0(b.RubblePerDay) + " m³/작업일 + 고르기 " + N0(b.LevelingArea) + " m² ÷ " + N0(b.LevelingPerDay) + " m²/작업일 (가정) = " + F1(MoundWorkDays(b)) + " 작업일",
                "DL(−)" + F1(-b.SeaBed) + " 해저 위에 돌을 부어 DL(−)" + F1(-b.MoundTop) + "까지 마운드(두께 " + F1(b.MoundThickness) + " m)를 쌓고, 케이슨 놓을 자리를 잠수부가 평평하게 고른다.",
                "케이슨 무게를 넓게 나눠 지반에 전하고, 케이슨이 수평으로 앉게 한다. 고르기가 틀어지면 케이슨이 기운다.",
                "사석 운반선(바지), 그래브 준설선, 잠수부, 측심기");
            Add(3, "케이슨 제작 (" + b.Caissons + "함)", b.Caissons + "함 × " + N0(b.CaissonCycleDays) + "일/함 (가정, 제작 1라인) = " + N0(CaissonMakeDays(b)) + "일 — 육상이라 가동률 적용 안 함",
                "철근 콘크리트 상자(폭 " + F1(b.CaissonWidth) + " m · 높이 " + F1(b.CaissonHeight) + " m · 길이 " + N0(b.CaissonLength) + " m 가정)를 만든다. 바다 쪽 칸은 파도를 흡수하는 유수실 [G].",
                "바다 위에서 콘크리트를 치지 않도록 땅에서 만들어 띄워 옮긴다. 해상 작업일을 줄이는 방법이다.",
                "플로팅 도크 또는 제작장 + 진수 설비, 거푸집, 콘크리트 펌프");
            Add(4, "케이슨 거치·속채움", b.Caissons + "함 × (거치 " + N0(b.SetDaysPerCaisson) + " + 속채움 " + N0(b.FillDaysPerCaisson) + ") = " + N0(SetWorkDays(b)) + " 작업일 (가정)",
                "케이슨을 예인해 와 물을 넣어 가라앉혀 마운드 위에 놓고, 칸 속을 모래·사석으로 채운다 [G].",
                "물을 넣어 가라앉힌 상태는 파도에 약하다. 바로 속을 채워 무게로 버티게 해야 다음 날 파도를 견딘다.",
                "예인선, 기중기선, 모래 운반선, 잠수부");
            Add(5, "상치 콘크리트", b.Caissons + "함 × " + N0(b.CapDaysPerCaisson) + " 작업일 (가정) — 단면 " + F1(b.CapArea) + " m²/m × " + N0(b.Extension) + " m = " + N0(b.CapVolume) + " m³",
                "케이슨 위 DL(+)" + F1(b.CaissonTop) + "에서 DL(+)" + F1(b.CapTop) + "까지 콘크리트를 치고, 바다 쪽에 마루 DL(+)" + F1(b.Crest) + " 파라펫을 세운다 [G].",
                "케이슨 위 DL(+)6.3은 고조위 DL(+)" + F1(b.HighWater) + "보다 낮아 밀물 때 잠긴다. 상치로 높여야 파도가 넘지 않는다.",
                "콘크리트 운반선, 펌프카, 거푸집");
            Add(6, "피복석·근고블록", N0(b.ArmorWorkDays) + " 작업일 (가정)",
                "마운드 비탈과 어깨에 큰 돌(피복석)과 콘크리트 근고블록을 덮는다 [G].",
                "케이슨 앞 마운드가 파도에 쓸려 나가면 케이슨이 밀린다 (세굴 방지).",
                "기중기선, 블록 운반선, 잠수부");
            Add(7, "마무리·준공 검사", "가정 " + N0(b.CloseDays) + "일",
                "부대 시설, 측량·검측, 준공 검사.", "설계대로 지어졌는지(마루 높이·법선) 확인하고 넘긴다.", "측량선");
            s.FocusWork = 4;
            foreach (var m in b.Milestones) s.Milestones.Add(m);

            DateTime At(int day) => b.Start.AddDays(day);
            DateTime Mid(int i) => At((es[i] + ef[i]) / 2);
            s.Steps.Add(new ConstructionStep { Date = b.Start, Title = "착공", Text = "2026.3.30 착공 [M]. 지금 방파제(1단계 3.1 km, 2016 준공) 북쪽 끝에서 250 m를 잇는다. 목적 = 항내 정온도 확보." });
            s.Steps.Add(new ConstructionStep { Date = At(es[1]), Title = "지반 개량 시작", Text = "케이슨 제작장이 돌기 시작하고, 바다에서는 연약 지반을 시멘트로 굳힌다. 해상 작업은 가동률 " + R + "(가정)로 계산." });
            s.Steps.Add(new ConstructionStep { Date = Mid(1), Title = "지반 개량 중", Text = "케이슨 제작은 육상이라 날씨와 관계없이 앞서 나간다 — 바다가 늦으면 케이슨이 쌓여 기다린다." });
            s.Steps.Add(new ConstructionStep { Date = At(es[2]), Title = "기초 사석", Text = "해저 DL(−)13.3 위에 돌을 부어 DL(−)10.0까지 마운드를 쌓는다 (" + N0(b.MoundVolume) + " m³)." });
            s.Steps.Add(new ConstructionStep { Date = At(es[4]), Title = "첫 케이슨 거치", Text = "케이슨 " + b.Caissons + "함이 이미 다 만들어져 기다리고 있다 (제작 여유 " + N0(es[4] - ef[3]) + "일). 하나씩 가라앉혀 놓고 속을 채운다." });
            s.Steps.Add(new ConstructionStep { Date = Mid(4), Title = "거치 중", Text = "북쪽(새 끝)으로 한 함씩 나아간다." });
            s.Steps.Add(new ConstructionStep { Date = At(es[5]), Title = "상치·피복", Text = "케이슨 위에 상치 콘크리트와 파라펫(마루 DL(+)12.5)을 치고, 마운드에 피복석·근고블록을 덮는다." });
            s.Steps.Add(new ConstructionStep { Date = At(ef[7]), Title = "논리 준공", Text = "가정한 속도로는 " + At(ef[7]).ToString("yyyy.M.d", CultureInfo.InvariantCulture) + "에 끝난다. 목표 2029.3까지 " + N0((b.Target - At(ef[7])).TotalDays) + "일 여유." });
            s.Steps.Add(new ConstructionStep { Date = b.Target, Title = "준공 목표", Text = "2029.3 준공 목표 [M]. 가동률이 " + (MinMarineRate(b) * 100).ToString("0", CultureInfo.InvariantCulture) + " % 아래로 떨어지면 이 계획으로는 목표를 넘긴다." });
            return s;
        }
    }

    public sealed class BreakwaterReportPart : StructureReportPart
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private readonly BreakwaterSpec _b;

        public BreakwaterReportPart(BreakwaterSpec b) { _b = b; }

        public override string Computed => "작업 날짜(물량 ÷ 작업 속도 ÷ 해상 가동률)·여유·주공정·필요 가동률";

        public override string StepColumn => "케이슨 (만듦 / 놓음)";
        public override string StepValue(DateTime date)
        {
            BreakwaterState st = BreakwaterProgress.At(_b, StandardSchedules.Breakwater(_b), date);
            return st.CaissonsMade + " / " + st.CaissonsSet + "함";
        }

        public override void WriteSections(StringBuilder sb, ref int number)
        {
            BreakwaterSpec b = _b;
            sb.AppendLine("## " + number++ + ". 단면과 물량 (1단계 표준단면을 연장 " + N0(b.Extension) + " m에 씀)");
            sb.AppendLine();
            sb.AppendLine("| 항목 | 값 | 근거 |");
            sb.AppendLine("|---|---|---|");
            sb.AppendLine("| 조위 | 고조위 DL(+)" + F2(b.HighWater) + ", 평균해수면 DL(+)" + F2(b.MeanSea) + ", 약최저저조위 DL 0 | [G] 표준단면도 |");
            sb.AppendLine("| 높이 | 해저 DL(−)" + F1(-b.SeaBed) + " · 마운드 위 DL(−)" + F1(-b.MoundTop) + " · 케이슨 위 DL(+)" + F1(b.CaissonTop) + " · 상치 위 DL(+)" + F1(b.CapTop) + " · 마루 DL(+)" + F1(b.Crest) + " | [G] |");
            sb.AppendLine("| 케이슨 | 폭 " + F1(b.CaissonWidth) + " m × 높이 " + F1(b.CaissonHeight) + " m × 길이 " + N0(b.CaissonLength) + " m → " + N0(b.Extension) + " ÷ " + N0(b.CaissonLength) + " = **" + b.Caissons + "함** | 높이는 계산, 폭은 단면도 칸 합 + 바깥 벽(가정), 길이 가정 |");
            sb.AppendLine("| 기초 사석 | 위 폭 " + F1(b.SeaBerm) + " + " + F1(b.CaissonWidth) + " + " + F1(b.HarborBerm) + " = " + F1(b.MoundTopWidth) + " m, 두께 " + F1(b.MoundThickness) + " m, 비탈 1:" + F1(b.MoundSlope)
                + " → 바닥 폭 " + F1(b.MoundBottomWidth) + " m, 단면 " + F2(b.MoundArea) + " m²/m → **" + N0(b.MoundVolume) + " m³** | 어깨 폭·비탈은 그림 어림(가정) |");
            sb.AppendLine("| 상치 콘크리트 | " + F1(b.CapWidth) + " m × (" + F1(b.CapTop) + " − " + F1(b.CaissonTop) + ") m = " + F2(b.CapArea) + " m²/m → **" + N0(b.CapVolume) + " m³** (파라펫 뺌) | [G] 폭·높이 |");
            sb.AppendLine("| 지반 개량 대상 | 마운드 바닥 폭 " + F1(b.MoundBottomWidth) + " m × " + N0(b.Extension) + " m = " + N0(b.DcmArea) + " m² | 개량률 As 41 ~ 99 %는 구역 폭을 몰라 면적만 |");
            sb.AppendLine();
            sb.AppendLine("- 케이슨 위(DL(+)" + F1(b.CaissonTop) + ")가 고조위(DL(+)" + F2(b.HighWater) + ")보다 " + F2(b.HighWater - b.CaissonTop) + " m 낮다. 조차가 큰 서해라 케이슨만으로는 밀물 때 잠기고, 상치 콘크리트·파라펫으로 마루를 고조위보다 " + F2(b.Crest - b.HighWater) + " m 높였다.");
            sb.AppendLine();

            sb.AppendLine("## " + number++ + ". 해상 작업 가동률과 준공 목표");
            sb.AppendLine();
            double target = (b.Target - b.Start).TotalDays, rMin = StandardSchedules.MinMarineRate(b);
            double marine = StandardSchedules.DcmWorkDays(b) + StandardSchedules.MoundWorkDays(b) + StandardSchedules.SetWorkDays(b) + StandardSchedules.CapWorkDays(b);
            sb.AppendLine("바다 위 작업은 파도·바람이 허락하는 날만 할 수 있다. 작업일 ÷ 가동률 = 달력 일수. 가동률을 바꿔 논리 준공을 다시 계산했다 (다른 값은 그대로).");
            sb.AppendLine();
            sb.AppendLine("| 해상 가동률 | 논리 준공 | 일수 | 목표(" + D(b.Target) + ")까지 |");
            sb.AppendLine("|---|---|---|---|");
            foreach (double r in new[] { 0.35, 0.40, rMin, 0.45, 0.50, b.MarineRate, 0.60, 0.70 })
            {
                int day = StandardSchedules.BreakwaterFinishDay(b, r);
                string label = Math.Abs(r - rMin) < 1e-9 ? "**" + P1(r) + " (경계)**" : Math.Abs(r - b.MarineRate) < 1e-9 ? P0(r) + " (기본 가정)" : P0(r);
                sb.AppendLine("| " + label + " | " + D(b.Start.AddDays(day)) + " | " + N0(day) + " | " + (target - day >= 0 ? N0(target - day) + "일 여유" : "**" + N0(day - target) + "일 늦음**") + " |");
            }
            sb.AppendLine();
            sb.AppendLine("- **목표를 지키는 가장 낮은 가동률 = " + P1(rMin) + "**. 손계산: 주공정의 육상 일수 " + N0(b.PrepDays + b.CloseDays) + "일 + 해상 작업일 " + F1(marine) + " ÷ r = " + N0(target) + "일 → r = " + F1(marine) + " ÷ " + N0(target - b.PrepDays - b.CloseDays)
                + " = " + P1(marine / (target - b.PrepDays - b.CloseDays)) + " (날 올림 무시).");
            StandardSchedules.BreakwaterLogic(b, b.MarineRate, out int[] es, out int[] ef);
            sb.AppendLine("- **케이슨 제작은 주공정이 아니다:** 제작 " + N0(StandardSchedules.CaissonMakeDays(b)) + "일이 " + D(b.Start.AddDays(ef[3])) + "에 끝나는데, 거치는 지반 개량·사석이 끝나는 " + D(b.Start.AddDays(es[4])) + "에야 시작한다 (여유 " + N0(es[4] - ef[3])
                + "일). 바다 작업이 공기를 정하므로, 제작장을 늘리는 것보다 해상 작업일을 줄이는 것(지반 개량선 추가, 사석 투하 속도)이 공기에 듣는다. 제작이 주공정이 되려면 가동률이 100 %를 넘어야 해서, 이 가정에서는 일어나지 않는다.");
            sb.AppendLine("- 피복석은 상치 콘크리트와 나란히 가며 여유 " + N0(ef[5] - ef[6]) + "일.");
            DateTime setA = b.Start.AddDays(es[4]), setB = b.Start.AddDays(ef[4]);
            bool winter = setA.Month == 12 || setA.Month <= 2 || setB.Month == 12 || setB.Month <= 2;
            if (winter)
                sb.AppendLine("- **계절 확인:** 이 계획에서 케이슨 거치(" + D(setA) + " ~ " + D(setB) + ")가 **겨울(12 ~ 2월)**에 걸린다. 가동률을 1년 내내 한 값(" + P0(b.MarineRate) + ")으로 두면 겨울을 따로 보지 못한다 → 아래 \"계절 반영\".");
            sb.AppendLine();
            sb.AppendLine("### 계절 반영 — 기상청 10년 파고 통계로 달마다 가동률을 나눔");
            sb.AppendLine();
            double mean = BreakwaterStructures.WestSeaCalmMean;
            var mh = new StringBuilder("| 달 |"); var mv = new StringBuilder("| 파고 1 m 미만 (서해 앞바다) |"); var mr = new StringBuilder("| 그달 가동률 (평균 " + P0(b.MarineRate) + " 기준) |");
            for (int m = 0; m < 12; m++)
            {
                mh.Append(" " + (m + 1) + "월 |");
                mv.Append(" " + BreakwaterStructures.WestSeaCalmShare[m].ToString("0.0", Invariant) + " |");
                mr.Append(" " + (b.MarineRate * BreakwaterStructures.WestSeaCalmShare[m] / mean * 100).ToString("0.0", Invariant) + " |");
            }
            sb.AppendLine(mh.ToString()); sb.AppendLine("|---" + string.Concat(System.Linq.Enumerable.Repeat("|---", 12)) + "|"); sb.AppendLine(mv.ToString()); sb.AppendLine(mr.ToString());
            sb.AppendLine();
            StandardSchedules.BreakwaterLogic(b, b.MarineRate, out int[] ses, out int[] sef, StandardSchedules.SeasonalPlan);
            int flatEnd = ef[ef.Length - 1], seasonEnd = sef[sef.Length - 1];
            sb.AppendLine("- 그달 가동률 = 1년 평균 " + P0(b.MarineRate) + " × (그달 비율 ÷ 12달 평균 " + mean.ToString("0.0", Invariant) + " %). **1년 평균은 그대로 두고 \"언제 쉬운가\"만 자료로 나눴다.**");
            sb.AppendLine("- 결과: 논리 준공 " + N0(flatEnd) + "일 → **" + N0(seasonEnd) + "일** (" + Signed(seasonEnd - flatEnd) + "일), 목표를 지키는 최소 가동률 " + P1(rMin) + " → **" + P1(StandardSchedules.MinMarineRate(b, StandardSchedules.SeasonalPlan)) + "**. "
                + "겨울에 느려진 만큼 봄·여름에 빨라져 준공은 거의 그대로다.");
            sb.AppendLine("- 그러나 **케이슨 거치는 " + N0(ef[4] - es[4]) + "일 → " + N0(sef[4] - ses[4]) + "일**로 늘어난다 (" + D(b.Start.AddDays(ses[4])) + " ~ " + D(b.Start.AddDays(sef[4])) + "). 물을 넣어 가라앉힌 뒤 속채움 전의 케이슨이 파도에 가장 약하므로, 준공일보다 **거치를 어느 계절에 하느냐**가 이 계획의 위험이다.");
            sb.AppendLine("- 한계: 1 m 미만 비율은 서해 앞바다 해역 전체 값이고(군산·부안·비안도 부이 포함), 바람·안개·조류는 없다. 케이슨 거치를 할 수 있는 파고가 1 m보다 낮다면 겨울 차이는 이보다 크다 (거치 허용 파고는 확인하지 못함 — 검증되지 않음). 출처: 기상청 「해양 기상·기후정보」 2026년 1 ~ 11월호, 최근 10년(2016 ~ 2025, 12월은 2015 ~ 2024).");
            sb.AppendLine();
            sb.AppendLine("### 대안 비교 — 어디에 장비를 더 넣어야 듣나");
            sb.AppendLine();
            sb.AppendLine("| 대안 | 가동률 " + P0(b.MarineRate) + "일 때 논리 준공 | 기본과 차이 | 목표를 지키는 최소 가동률 | 거치 시작 · 케이슨 제작 끝 |");
            sb.AppendLine("|---|---|---|---|---|");
            int baseDay = StandardSchedules.BreakwaterFinishDay(b, b.MarineRate);
            foreach (BreakwaterPlan plan in StandardSchedules.BreakwaterPlans)
            {
                StandardSchedules.BreakwaterLogic(b, b.MarineRate, out int[] pes, out int[] pef, plan);
                int day = pef[pef.Length - 1];
                sb.AppendLine("| " + plan.Name + " | " + N0(day) + "일 (" + D(b.Start.AddDays(day)) + ") | " + (plan == StandardSchedules.BreakwaterPlans[0] ? "기준" : day == baseDay ? "0 (효과 없음)" : "**" + Signed(day - baseDay) + "일**")
                    + " | " + P1(StandardSchedules.MinMarineRate(b, plan)) + " | " + N0(pes[4]) + " · " + N0(pef[3]) + "일 |");
            }
            sb.AppendLine();
            sb.AppendLine("- **지반 개량선을 2척으로** 하면 지반 개량이 주공정이라 그대로 172일 준다. **케이슨 제작장을 늘리는 것은 효과가 없다** — 제작은 이미 여유 안이다. 같은 \"공기 단축\"이라도 주공정 위에 장비를 넣어야 듣는다.");
            sb.AppendLine("- **겹치기(SS):** 사석이 반쯤 끝나면 앞쪽부터 케이슨을 놓기 시작한다고 보면(가정) 65일 준다. 실제로는 사석 고르기와 거치 장비가 같은 바다에서 서로 비켜야 해서 이만큼 줄지는 현장 조건에 달렸다.");
            sb.AppendLine("- 개량선 2척 + 겹치기면 거치 시작이 케이슨 제작이 끝나는 날과 같아진다 — 이때부터는 **제작에 여유가 없다** — 제작이 하루 늦으면 거치도 준공도 하루 늦는다 (손계산: 거치 시작 381일 → 끝 max(381 + 71, 451) = 452일). 공기를 줄인 만큼 육상 제작장 관리가 중요해진다.");
            sb.AppendLine("- 비용(장비 임대료·제작장)은 단가 자료가 없어 비교하지 않았다. 실제 판단은 줄어든 날 × 하루 간접비와 장비 추가 비용을 견준다.");
            sb.AppendLine();
            sb.AppendLine("- 숫자는 작업 속도 가정(지반 개량 " + N0(b.DcmAreaPerDay) + " m²/작업일 등)에 따라 바뀐다. 이 절이 보여 주는 것은 값보다 **판단 방법**이다: 실제 계획에서는 현장의 파고 기록으로 월별 가동률을 정하고 이 표를 다시 만든다.");
            sb.AppendLine();

            sb.AppendLine("## " + number++ + ". 위치 검산");
            sb.AppendLine();
            sb.AppendLine("- OpenStreetMap 방파제 윤곽은 긴 변 " + N0(b.OsmLength) + " m로, 자료의 3.1 km와 **맞지 않는다** (" + N0(b.OsmLength / b.ExistingLength * 100) + " %). 방향(" + F1(b.AxisAzimuth) + "°, 남남동)은 보도자료 평면도와 같다.");
            sb.AppendLine("- 그래서 OSM 윤곽의 **북쪽 끝을 지금 방파제 끝**으로 보고, 남쪽은 자료 길이 3.1 km로 늘렸다 (가정). 연장 250 m는 평면도대로 북쪽 끝에 잇는다.");
            sb.AppendLine("- 검산: 방파제에서 동쪽 새만금 방조제까지 위성 지형에서 약 6.1 km, 평면도 축척으로 약 6.4 km.");
            sb.AppendLine("- 위성 지형(2011 ~ 2015 촬영)에는 바다가 0 m로 평평하고, 2016년 준공한 방파제와 신항 부지가 아직 없다.");
            sb.AppendLine();
        }

        public override IEnumerable<string> LimitLines
        {
            get
            {
                yield return "- **가정 (단면):** 연장부 단면은 공개되지 않아 1단계 표준단면(케이슨식 혼성제)과 같다고 봤다. 케이슨 길이 " + N0(_b.CaissonLength) + " m, 바깥 벽 두께, 마운드 어깨 폭·비탈은 그림용 가정이다.";
                yield return "- **가정 (속도):** 작업 속도(지반 개량 " + N0(_b.DcmAreaPerDay) + " m², 사석 " + N0(_b.RubblePerDay) + " m³, 고르기 " + N0(_b.LevelingPerDay) + " m²/작업일, 케이슨 " + N0(_b.CaissonCycleDays) + "일/함 등)와 해상 가동률 "
                    + P0(_b.MarineRate) + "는 출처가 없는 가정이다. 결론은 \"필요한 가동률\"로만 쓴다.";
                yield return "- **다루지 않은 것:** 소파·근고 블록 제작장, 연차별 예산 배정, 지반 개량 뒤 양생·침하 대기, 바람·안개·조류(계절은 파고 비율로만 반영), 장비 추가 비용. 작업 겹침(SS)은 대안 표에만 있고 기본 계획에는 없다.";
                yield return "- **높이 기준:** 도면의 DL은 약최저저조위 = 0이고, 위성 지형은 평균해수면 근처 = 0이다. 3D는 DL − " + F2(_b.MeanSea) + " m로 바꿔 그렸다.";
            }
        }

        private static string N0(double v) => v.ToString("N0", Invariant);
        private static string F1(double v) => v.ToString("0.0", Invariant);
        private static string F2(double v) => v.ToString("0.00", Invariant);
        private static string P0(double v) => (v * 100).ToString("0", Invariant) + " %";
        private static string P1(double v) => (v * 100).ToString("0.0", Invariant) + " %";
        private static string Signed(double v) => (v > 0 ? "+" : v < 0 ? "−" : "") + N0(Math.Abs(v));
        private static string D(DateTime d) => d.ToString("yyyy.M.d", Invariant);
    }

    /// <summary>그날 방파제에서 다 된 부분 (단면·3D 그리기용)</summary>
    public sealed class BreakwaterState
    {
        /// <summary>작업 진행률 0 ~ 1: 지반 개량, 사석, 상치, 피복</summary>
        public double Dcm, Mound, Cap, Armor;
        /// <summary>만든 케이슨, 놓은 케이슨 (정수), 지금 놓는 케이슨의 진행 0 ~ 1</summary>
        public int CaissonsMade, CaissonsSet;
        public double Setting;
    }

    public static class BreakwaterProgress
    {
        public static BreakwaterState At(BreakwaterSpec b, ConstructionSchedule s, DateTime date)
        {
            double P(int i)
            {
                ScheduleWork w = s.Works[i];
                if (date <= w.Start) return 0;
                if (date >= w.Finish) return 1;
                return (date - w.Start).TotalDays / w.Days;
            }
            int n = b.Caissons;
            double set = P(4) * n;
            return new BreakwaterState
            {
                Dcm = P(1), Mound = P(2), Cap = P(5), Armor = P(6),
                CaissonsMade = (int)Math.Floor(P(3) * n + 1e-9),
                CaissonsSet = (int)Math.Floor(set + 1e-9),
                Setting = set - Math.Floor(set + 1e-9),
            };
        }
    }
}

namespace CivilTwin.Core
{
    /// <summary>방파제 대안 하나 (지반 개량선 척수, 케이슨 제작 라인 수, 사석·거치 겹치기)</summary>
    public sealed class BreakwaterPlan
    {
        public string Name = "";
        public int DcmBarges = 1;
        public int CaissonLines = 1;
        public bool Overlap;
        /// <summary>해상 가동률을 달마다 다르게 (기상청 서해 앞바다 파고 통계의 모양)</summary>
        public bool Seasonal;
    }
}
