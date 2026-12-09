using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CivilTwin.Core
{
    /// <summary>
    /// 고층 건물 공정 (2026-12-09, 쌍용건설 마리나베이샌즈 호텔). 자료의 날짜가 꽤 있다:
    ///   수주 2007.9 · 23층 연결 2009.3 · 상량(55층 골조) 2009.7.8 · 스카이파크 철골 2009.12 말 · 준공 2010.3
    ///   골조 착공은 "착공 18개월 만에 골조 완료"(기사)로 거꾸로 계산: 2009.7.8 − 18개월 = 2008.1.8
    ///   스카이파크 인양 시작은 "13주"(Arup)로 거꾸로 계산: 2009.12.31 − 91일 = 2009.10.1
    /// 이 날짜로 **층당 일수를 거꾸로 계산**해 기사의 "3~4일에 1개 층"과 비교하는 것이 이 구조물의 핵심 검산이다 (TowerReportPart).
    /// </summary>
    public static partial class StandardSchedules
    {
        /// <summary>골조 구간의 층당 일수 = 기간 ÷ 층수</summary>
        public static double CycleDays(DateTime from, DateTime to, int floors) => (to - from).TotalDays / floors;

        public static double LowerCycle(TowerSpec t) => CycleDays(t.FrameStart, t.JoinDate, t.JoinFloor);
        public static double UpperCycle(TowerSpec t) => CycleDays(t.JoinDate, t.TopOut, t.Floors - t.JoinFloor);
        public static double AverageCycle(TowerSpec t) => CycleDays(t.FrameStart, t.TopOut, t.Floors);

        /// <summary>
        /// 경사 구간이 더 쓴 일수 (상한): 아래쪽 층을 위쪽(표준층) 속도로 지었다면 줄었을 날 = (아래 층당 − 위 층당) × 아래 층수.
        /// 마리나베이샌즈: (18.174 − 4.031) × 23 = 325.3일. 아래층은 평면도 다를 수 있어 전부 경사 때문이라고 단정하지 않는다 (상한).
        /// </summary>
        public static double InclineExtraDays(TowerSpec t) => (LowerCycle(t) - UpperCycle(t)) * t.JoinFloor;

        /// <summary>골조 기간 가운데 아래쪽(경사) 구간이 차지한 비율 (마리나베이샌즈 418 / 547 = 0.764). 층수 비율(23/55 = 0.418)과 비교한다.</summary>
        public static double LowerShareOfFraming(TowerSpec t) => (t.JoinDate - t.FrameStart).TotalDays / (t.TopOut - t.FrameStart).TotalDays;

        /// <summary>모든 층을 기사의 속도(일/층)로 지었다면 걸릴 일수</summary>
        public static double FramingDaysAt(TowerSpec t, double cycle) => t.Floors * cycle;

        /// <summary>조각 하나를 들어 올리는 시간 = 높이 ÷ 속도 (시간)</summary>
        public static double LiftHours(TowerSpec t) => t.LiftHeight / t.LiftSpeed;

        /// <summary>인양 작업 일수 = 조각 수 × (인양 하루 + 간격 5일)</summary>
        public static double LiftDays(TowerSpec t) => t.Segments.Count * (t.LiftDaysPerSegment + t.LiftIntervalDays);

        /// <summary>고층 건물 공정 (작업 날짜 = 자료 또는 자료에서 거꾸로 계산, 사이를 메운 것은 가정)</summary>
        public static ConstructionSchedule Tower(TowerSpec t)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            var s = new ConstructionSchedule
            {
                Title = t.Company + " " + t.Name + " (" + t.TypeName + ")",
                Name = t.Name,
                Kind = StructureKind.Tower,
                ProjectStart = t.Award,
                Completion = t.Completion,
                Sources = t.Sources,
                SourceNote = "수주 2007.9·23층 연결 2009.3·준공 2010.3은 달만 있어 1일로, 골조 착공 2008.1.8은 \"18개월 만에 골조\"에서, 인양 시작 2009.10.1은 \"13주\"에서 거꾸로 계산했다.",
                Notes = "지하·기초(D-Wall, 지하 3층)는 리조트 전체 공사(2007.1 시작, Arup)와 겹쳐 따로 나누지 않았다. 객실 마감·설비 기간은 자료가 없다.",
            };
            void Add(string name, DateTime start, DateTime finish, int[] pred, bool assumed, string source, string what, string why, string equip)
            {
                s.Works.Add(new ScheduleWork { Name = name, Start = start, Finish = finish, Predecessors = pred, Assumed = assumed, Source = source,
                    What = what, Why = why, Equipment = equip });
            }
            string D(DateTime d) => d.ToString("yyyy.M.d", CultureInfo.InvariantCulture);
            Add("준비·지하 (수주 → 골조 착공)", t.Award, t.FrameStart, new int[0], true,
                "[K] 2007.9 수주. 끝 = 골조 착공 " + D(t.FrameStart) + " (상량 2009.7.8 − 18개월, 역산)",
                "매립지 위에 지하 3층을 판다. 흙막이는 버팀대 없이 둥근 지하연속벽(도넛·땅콩형 D-Wall, 지름 100·75 m)으로 버틴다 [S].",
                "물이 많은 매립지라 땅을 파는 동안 벽이 무너지지 않고 물이 들어오지 않아야 그 위에 동을 세울 수 있다.",
                "지하연속벽 장비(그래브·하이드로밀), 굴착기, 덤프트럭, 타워크레인 설치");
            Add("하부 골조 1~" + t.JoinFloor + "층 (경사 동)", t.FrameStart, t.JoinDate, new[] { 0 }, true,
                "시작 역산 " + D(t.FrameStart) + ", 끝 [K] 2009.3 23층 연결 (달만, 1일로)",
                "서측 동은 곧게, 동측 동은 기울여 올린다. 기울어진 벽을 곧은 벽에 강재 스트럿으로 받치고(" + string.Join("·", Array.ConvertAll(t.StrutFloors, f => f + "층")) + ", 단마다 최대 "
                + t.StrutCapacityTons.ToString("N0", CultureInfo.InvariantCulture) + " t), 벽 속 수직 포스트텐션 강선을 층마다 긴장한다 [S][A]. " + t.JoinFloor + "층에서 트랜스퍼(링크) 트러스로 두 동을 잇는다.",
                "기울어진 동은 자기 무게로 옆으로 넘어가려 한다. 두 동이 이어지기 전에는 스트럿과 강선이 그 힘을 대신 받는다.",
                "타워크레인, 시스템 거푸집, 강재 스트럿, 포스트텐션 잭, 24시간 변위 계측");
            Add("상부 골조 " + (t.JoinFloor + 1) + "~" + t.Floors + "층 (표준층)", t.JoinDate, t.TopOut, new[] { 1 }, false,
                "[K] 2009.3 23층 연결 ~ 2009.7.8 55층 골조 완료·상량식",
                "두 동이 하나가 된 뒤 같은 모양의 층을 반복해 올린다. 기사: \"3~4일 만에 1개 층\" [K].",
                "같은 층을 반복하면 거푸집·철근·콘크리트 작업이 공장처럼 돌아 빨라진다.",
                "타워크레인, 시스템 거푸집, 콘크리트 펌프, 점프 리프트(층을 막아 엘리베이터를 일찍 씀 [S])");
            Add("스카이파크 지상 조립·인양 장비", t.TopOut, t.LiftStart, new[] { 2 }, true,
                "자료 없음: 상량 " + D(t.TopOut) + " ~ 인양 시작 " + D(t.LiftStart) + "(역산) 사이를 이 작업으로 둔다 (가정)",
                "14개 조각(브리지 트러스·박스 거더·캔틸레버)을 지상에서 조립하고, 동 꼭대기에 인양 갠트리와 스트랜드 잭을 단다 [A].",
                "200 m 위에서 철골을 하나씩 짜면 느리고 위험하다. 땅에서 크게 짜서 통째로 올린다.",
                "크롤러 크레인, 인양 갠트리(1,905 t [A]), 스트랜드 잭");
            Add("스카이파크 인양 (" + t.Segments.Count + "조각)", t.LiftStart, t.LiftEnd, new[] { 3 }, false,
                "[A] 철골 세우기 2009.12 말 완료, 14조각 \"just under 13 weeks\" → 시작 역산 " + D(t.LiftStart),
                "조각을 시간당 " + t.LiftSpeed.ToString("0") + " m로 " + t.LiftHeight.ToString("0") + " m 들어 올려 제자리로 밀어 넣는다. 한 조각에 거의 하루, 다음 조각까지 5일(볼트 조임·측량) [A].",
                "다리(교량)를 놓을 때 쓰는 방법이다. 동 사이 50 m가 넘는 빈 곳과 66.5 m 캔틸레버에는 받칠 곳이 없다.",
                "스트랜드 잭(케이블 77 km [A]), 인양 갠트리, 이동식 인양 갠트리(캔틸레버)");
            Add("객실 마감·설비", t.JoinDate, t.Completion, new[] { 1 }, true,
                "자료 없음: 23층 연결 뒤 아래층부터 시작했다고 보고(가정), 끝 = 준공 [S] 2010.3",
                "2,561개 객실의 벽·바닥·창, 엘리베이터, 전기·기계 설비를 넣는다.",
                "골조가 올라가는 동안 아래층부터 마감을 따라 올라가야 공기를 맞춘다.", "고소작업대, 리프트, 엘리베이터");
            Add("스카이파크 마감 (수영장·조경)", t.LiftEnd, t.Completion, new[] { 4 }, true,
                "자료 없음: 철골 완료 뒤 ~ 준공까지로 둔다 (가정). 스카이파크 개장 2010.6.24 [A]",
                "길이 146 m 인피니티 풀, 나무 500그루와 흙 2,200 m³, 식당을 얹는다 [A].",
                "철골이 다 걸려야 그 위에 바닥과 물을 얹을 수 있다.", "타워크레인, 고소작업대");
            s.FocusWork = 1;
            foreach (var m in t.Milestones) s.Milestones.Add(m);

            ScheduleWork lower = s.Works[1], upper = s.Works[2], lift = s.Works[4];
            DateTime Mid(ScheduleWork w) => w.Start.AddDays(Math.Round(w.Days / 2.0));
            string C(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
            s.Steps.Add(new ConstructionStep { Date = t.Award, Title = "수주 — 매립지", Text = "마리나베이 매립지. 쌍용건설이 호텔 3개 동을 단독 수주했다 (2007.9). 먼저 지하 3층을 판다." });
            s.Steps.Add(new ConstructionStep { Date = t.FrameStart, Title = "골조 착공", Text = "지상 골조 시작 (상량 18개월 전, 역산). 서측 동은 곧게, 동측 동은 기울여 오른다." });
            s.Steps.Add(new ConstructionStep { Date = Mid(lower), Title = "경사 동 받치기", Text = "1·2동의 기울어진 벽을 강재 스트럿(8·14·20층)으로 곧은 벽에 받친다. 3동은 거의 곧아 받침이 없다." });
            s.Steps.Add(new ConstructionStep { Date = t.JoinDate, Title = "23층 연결", Text = "동측 동이 지상 70 m(23층)에서 서측 동과 만난다. 링크 트러스로 이어 하나가 된다. 여기까지 층당 " + C(LowerCycle(t)) + "일 (역산)." });
            s.Steps.Add(new ConstructionStep { Date = Mid(upper), Title = "표준층 반복", Text = "같은 층을 반복해 빠르게 오른다. 23층 연결 ~ 상량을 나누면 층당 " + C(UpperCycle(t)) + "일 — 기사의 3~4일과 맞는다." });
            s.Steps.Add(new ConstructionStep { Date = t.TopOut, Title = "상량 (55층)", Text = "55층 골조 완료·상량식 (2009.7.8). 이제 꼭대기를 잇는 스카이파크." });
            s.Steps.Add(new ConstructionStep { Date = t.LiftStart, Title = "인양 시작", Text = "지상에서 조립한 조각을 " + t.LiftHeight.ToString("0") + " m 위로 들어 올린다 (시간당 " + t.LiftSpeed.ToString("0") + " m, 한 조각 약 " + C(LiftHours(t)) + "시간)." });
            s.Steps.Add(new ConstructionStep { Date = Mid(lift), Title = "브리지·거더", Text = "동 사이 브리지 트러스와 3동 위 박스 거더를 차례로 올린다 (순서는 그림용 가정)." });
            s.Steps.Add(new ConstructionStep { Date = t.LiftEnd, Title = "스카이파크 철골 완료", Text = "캔틸레버 66.5 m까지 14조각 완료 (2009.12 말). 계산: 14 × (1 + 5일) = " + LiftDays(t).ToString("0") + "일 = " + (LiftDays(t) / 7).ToString("0.0", CultureInfo.InvariantCulture) + "주, 자료 13주." });
            s.Steps.Add(new ConstructionStep { Date = t.Completion, Title = "준공", Text = "준공 2010.3 [S]. 부분 개장 2010.4.27, 공식 개장 6.23, 스카이파크 6.24 [A]." });
            s.Steps.Sort((x, y) => x.Date.CompareTo(y.Date));
            return s;
        }
    }

    /// <summary>고층 건물 보고서 부분: 층당 일수 역산, 스카이파크 인양 검산</summary>
    public sealed class TowerReportPart : StructureReportPart
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private readonly TowerSpec _t;

        public TowerReportPart(TowerSpec t) { _t = t; }

        public override string Computed => "여유·주공정·층당 일수·인양 일수";

        public override string StepColumn => "골조 층 / 스카이파크 조각";
        public override string StepValue(DateTime date)
        {
            TowerState st = TowerProgress.At(_t, StandardSchedules.Tower(_t), date);
            return st.Floors.ToString("0", Invariant) + "층 / " + st.LiftedSegments + "조각";
        }

        public override void WriteSections(StringBuilder sb, ref int number)
        {
            TowerSpec t = _t;
            double lo = StandardSchedules.LowerCycle(t), up = StandardSchedules.UpperCycle(t), avg = StandardSchedules.AverageCycle(t);
            sb.AppendLine("## " + number++ + ". 골조 속도: 자료의 날짜로 층당 일수를 거꾸로 계산");
            sb.AppendLine();
            sb.AppendLine("| 구간 | 기간 | 일수 | 층수 | 층당 일수 |");
            sb.AppendLine("|---|---|---|---|---|");
            sb.AppendLine("| 1~" + t.JoinFloor + "층 (경사 동, 스트럿·포스트텐션) | " + D(t.FrameStart) + " ~ " + D(t.JoinDate) + " | " + N0((t.JoinDate - t.FrameStart).TotalDays) + " | " + t.JoinFloor + " | **" + F1(lo) + "** |");
            sb.AppendLine("| " + (t.JoinFloor + 1) + "~" + t.Floors + "층 (표준층) | " + D(t.JoinDate) + " ~ " + D(t.TopOut) + " | " + N0((t.TopOut - t.JoinDate).TotalDays) + " | " + (t.Floors - t.JoinFloor) + " | **" + F1(up) + "** |");
            sb.AppendLine("| 전체 | " + D(t.FrameStart) + " ~ " + D(t.TopOut) + " | " + N0((t.TopOut - t.FrameStart).TotalDays) + " | " + t.Floors + " | " + F1(avg) + " |");
            sb.AppendLine();
            sb.AppendLine("- 기사의 \"3~4일 만에 1개 층\"을 55개 층 모두에 쓰면 " + N0(StandardSchedules.FramingDaysAt(t, t.ReportedCycleMin)) + " ~ " + N0(StandardSchedules.FramingDaysAt(t, t.ReportedCycleMax))
                + "일인데, 자료의 골조 기간은 " + N0((t.TopOut - t.FrameStart).TotalDays) + "일(18개월)이다. 평균 층당 " + F1(avg) + "일.");
            sb.AppendLine("- 23층 연결(2009.3)을 경계로 나누면 위쪽 " + (t.Floors - t.JoinFloor) + "개 층은 층당 " + F1(up) + "일로 기사의 3~4일과 맞고, 아래쪽 " + t.JoinFloor + "개 층이 층당 " + F1(lo) + "일이다.");
            sb.AppendLine("- 아래쪽에서 한 일은 자료에 있다: 기울어진 벽을 받치는 강재 스트럿 3단(" + string.Join("·", Array.ConvertAll(t.StrutFloors, f => f + "층")) + "), 층마다 긴장한 수직 포스트텐션, 23층 트랜스퍼 트러스 [S][A]. 다만 그 일이 층당 며칠씩 더 걸렸는지는 자료가 없어 나누지 않는다.");
            sb.AppendLine("- 확인할 것: 골조 착공일은 \"착공 18개월 만에\"에서 역산했고, 23층 연결은 달만 있다(1일로). 연결을 3.15로 두면 아래 " + F1(StandardSchedules.CycleDays(t.FrameStart, new DateTime(2009, 3, 15), t.JoinFloor))
                + "일, 위 " + F1(StandardSchedules.CycleDays(new DateTime(2009, 3, 15), t.TopOut, t.Floors - t.JoinFloor)) + "일로 결론은 같다.");
            sb.AppendLine();
            double frame = (t.TopOut - t.FrameStart).TotalDays, extra = StandardSchedules.InclineExtraDays(t);
            sb.AppendLine("**경사 구간이 공기에 준 영향 (상한)**");
            sb.AppendLine();
            sb.AppendLine("| 비교 | 값 |");
            sb.AppendLine("|---|---|");
            sb.AppendLine("| 아래 " + t.JoinFloor + "개 층을 위쪽 속도(" + F1(up) + "일)로 지었다면 | " + t.JoinFloor + " × " + F1(up) + " = " + N0(t.JoinFloor * up) + "일 |");
            sb.AppendLine("| 실제 아래 " + t.JoinFloor + "개 층 | " + N0((t.JoinDate - t.FrameStart).TotalDays) + "일 |");
            sb.AppendLine("| 차이 = 경사 구간이 더 쓴 날 | **" + N0(extra) + "일** (골조 " + N0(frame) + "일의 " + N0(extra / frame * 100) + " %) |");
            sb.AppendLine("| 층수 비율 ↔ 기간 비율 | 층수로 " + N0(100.0 * t.JoinFloor / t.Floors) + " %인 구간이 골조 기간의 **" + N0(StandardSchedules.LowerShareOfFraming(t) * 100) + " %** |");
            sb.AppendLine();
            sb.AppendLine("- 이 " + N0(extra) + "일이 \"두 동이 이어지기 전까지 기울어진 동을 붙잡아 두는 일\"(스트럿·포스트텐션·트러스·계측)에 든 시간의 **상한**이다. 아래층은 로비·아트리움처럼 평면이 위층과 다를 수 있어, 차이 전부가 경사 때문이라고 단정하지 않는다.");
            sb.AppendLine("- 공정표에서 모든 작업이 주공정(여유 0일)으로 나오는 이유: 작업 기간을 자료의 두 날짜 차이로 채워 실제를 그대로 이어 붙였기 때문이다. 작업별 실제 시작·끝 자료가 없어 **어느 작업에 여유가 있었는지는 판단할 수 없다.** 이 공정표로 말할 수 있는 것은 \"어느 구간이 오래 걸렸나\"(이 절)이다.");
            sb.AppendLine();

            sb.AppendLine("## " + number++ + ". 스카이파크 인양 검산");
            sb.AppendLine();
            sb.AppendLine("| 조각 | 개수 | 하나 (t, Arup 어림) | 합계 (t) |");
            sb.AppendLine("|---|---|---|---|");
            foreach (string kind in new[] { "브리지 트러스", "박스 거더", "캔틸레버" })
            {
                int n = 0; double w = 0;
                foreach (SkyParkSegment g in t.Segments) if (g.Kind == kind) { n++; w = g.Tons; }
                sb.AppendLine("| " + kind + " | " + n + " | " + N0(w) + " | " + N0(n * w) + " |");
            }
            sb.AppendLine("| 합계 | " + t.Segments.Count + " | | **" + N0(t.TotalSegmentTons) + "** |");
            sb.AppendLine();
            sb.AppendLine("- 한 조각 인양 시간 = " + N0(t.LiftHeight) + " m ÷ " + N0(t.LiftSpeed) + " m/시간 = " + F1(StandardSchedules.LiftHours(t)) + "시간 → Arup \"거의 하루\"와 맞는다 (시험 인양·밀어 넣기 포함).");
            sb.AppendLine("- 인양 기간 = " + t.Segments.Count + "조각 × (" + N0(t.LiftDaysPerSegment) + "일 + 간격 " + N0(t.LiftIntervalDays) + "일) = " + N0(StandardSchedules.LiftDays(t)) + "일 = "
                + F1(StandardSchedules.LiftDays(t) / 7.0) + "주. 자료는 \"13주 조금 안 됨\" — " + N0(t.ReportedLiftWeeks * 7 - StandardSchedules.LiftDays(t)) + "일 차이. Arup은 박스 거더를 60 m에서 멈춰 방향을 맞췄다고 적었다 (그 일수는 자료 없음).");
            sb.AppendLine("- 무게: 14조각 합계 " + N0(t.TotalSegmentTons) + " t. 기사마다 스카이파크 철골이 5,000 t(머니투데이 2010-03-23)과 7,000 t(다른 기사)으로 엇갈리는데, Arup은 \"가설 강재를 포함해 7,000 t 이상\"을 올렸다고 적었다. 5,000 t은 인양 조각, 7,000 t은 가설 강재까지 센 값으로 보면 둘 다 맞는다 (해석, 확인하지 않음).");
            sb.AppendLine("- 위치 검산: OpenStreetMap 스카이파크 윤곽의 남쪽 끝 ~ 북쪽 끝 = " + N0(t.AxisLength) + " m (Arup 340 m). 캔틸레버 66.5 m의 시작점(" + N0(t.AxisLength - t.Cantilever) + " m)은 3동 중심(" + N0(t.TowerStation(2)) + " m) 근처다.");
            sb.AppendLine();
        }

        public override IEnumerable<string> LimitLines
        {
            get
            {
                yield return "- **가정 (모양):** 동의 길이 " + N0(_t.TowerLength) + " m·위쪽 폭 " + N0(_t.TowerWidth) + " m, 동측 동이 바닥 아트리움 폭(1동 40 · 2동 20 · 3동 10 m, Arup)에서 23층까지 곡선으로 줄어 만난다고 그렸다. 층 높이는 23층 70 m(기사)와 스카이파크 191 m(Arup) 사이를 직선으로.";
                yield return "- **가정 (순서):** 스카이파크 조각은 1~2동 브리지 → 2~3동 브리지 → 3동 위 박스 거더 → 캔틸레버 순서로 그렸다. 스트럿은 상량 때 뜯었다고 그렸다 (뜯은 때는 자료 없음).";
                yield return "- **기울기:** 기사·쌍용건설은 \"지면에서 최대 52°\"라고 쓴다. 수직에서 재면 38°다. 어느 기준인지 원문이 밝히지 않아 그림에는 쓰지 않았다.";
                yield return "- **지형:** 위성 지형(DSM)에 호텔 동이 거의 잡히지 않아 호텔 자리를 지반고 4 m로 평평하게 했다 (Arup RL 295 − 191 m = RL 104, 싱가포르 RL = 높이 기준 + 100 m 관례로 봄 — 가정).";
            }
        }

        private static string N0(double v) => v.ToString("N0", Invariant);
        private static string F1(double v) => v.ToString("0.0", Invariant);
        private static string D(DateTime d) => d.ToString("yyyy.M.d", Invariant);
    }

    /// <summary>그날 고층 건물에서 다 된 부분 (3D·단면 그리기용)</summary>
    public sealed class TowerState
    {
        /// <summary>골조가 올라간 층 수 (세 동 같음, 소수 = 짓는 중인 층)</summary>
        public double Floors;
        /// <summary>가설 스트럿이 서 있는 층 (1·2동)</summary>
        public readonly List<int> Struts = new List<int>();
        /// <summary>1·2동 꼭대기 철골(현장 조립) 진행률 0 ~ 1, 들어 올린 조각 수, 지금 들어 올리는 조각의 높이 비율</summary>
        public double TopFrames;
        public int LiftedSegments;
        public double LiftingFraction;
    }

    /// <summary>
    /// 고층 건물 공정 진행 → 그날 다 된 부분 (2026-12-09).
    ///   층: 하부 골조 진행률 × 23 + 상부 골조 진행률 × 32 (자료 날짜 사이는 일정 속도, 그림용)
    ///   스트럿: 1·2동, 골조가 그 층을 넘으면 세우고 상량 때 뜯는다 (뜯는 때는 가정)
    ///   스카이파크: 지상 조립 작업 진행률만큼 1·2동 꼭대기 철골, 인양 작업 진행률 × 14개 조각 (조각마다 같은 시간, 그림용)
    /// </summary>
    public static class TowerProgress
    {
        private static double Progress(ConstructionSchedule s, int i, DateTime d)
        {
            ScheduleWork w = s.Works[i];
            double t = (d - w.Start).TotalDays / (w.Finish - w.Start).TotalDays;
            return t < 0 ? 0 : t > 1 ? 1 : t;
        }

        public static TowerState At(TowerSpec t, ConstructionSchedule s, DateTime date)
        {
            var st = new TowerState();
            st.Floors = Progress(s, 1, date) * t.JoinFloor + Progress(s, 2, date) * (t.Floors - t.JoinFloor);
            if (date < t.TopOut)
                foreach (int f in t.StrutFloors) if (st.Floors >= f + 1) st.Struts.Add(f);
            st.TopFrames = Progress(s, 3, date);
            double lift = Progress(s, 4, date) * t.Segments.Count;
            st.LiftedSegments = (int)Math.Floor(lift + 1e-9);
            st.LiftingFraction = st.LiftedSegments < t.Segments.Count ? lift - st.LiftedSegments : 0;
            return st;
        }
    }
}
