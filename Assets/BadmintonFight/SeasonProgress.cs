using System;

namespace BadmintonFight
{
    internal sealed class SeasonProgress
    {
        private readonly bool[] studied = new bool[3];

        public const int DaysPerCup = 10;
        public const int ActionsPerDay = 2;

        public int Stage { get; private set; }
        public int Day { get; private set; } = 1;
        public int ActionsLeft { get; private set; } = ActionsPerDay;
        public bool CupDue { get; private set; }
        public int DaysLeft => DaysPerCup - Day + 1;
        public int Experience { get; private set; }
        public int Level => 1 + Experience / 30;
        public int Tier => Level >= 5 ? 2 : Level >= 3 ? 1 : 0;
        public int StepSkill { get; private set; }
        public int SmashSkill { get; private set; }
        public int Gauge { get; private set; }
        public int Wins { get; private set; }

        public bool CanStudy(int lesson) => !studied[lesson];

        public bool Rest()
        {
            if (ActionsLeft != 0 || CupDue)
                return false;
            if (Day == DaysPerCup)
                CupDue = true;
            else
            {
                Day++;
                ActionsLeft = ActionsPerDay;
            }
            return true;
        }

        public int TalkToTeammate()
        {
            if (!SpendAction())
                return 0;
            int before = Gauge;
            Charge(10);
            return Gauge - before;
        }

        public void Study(int lesson)
        {
            if (!CanStudy(lesson) || !SpendAction())
                return;
            studied[lesson] = true;
            Charge(35);
        }

        public int Train(bool steps, int successes)
        {
            if (!SpendAction())
                return 0;

            int gained = 6 + successes * 4;
            Experience += gained;
            if (steps)
                StepSkill += successes;
            else
                SmashSkill += successes;
            return gained;
        }

        public void RallyCharge() => Charge(15);

        public void UseSmash() => Gauge = 0;

        public void FinishCup(bool won)
        {
            Stage++;
            ResetCalendar();
            Experience += won ? 24 : 12;
            if (won)
                Wins++;
            Array.Clear(studied, 0, studied.Length);
        }

        public void Reset()
        {
            Stage = 0;
            ResetCalendar();
            Experience = 0;
            StepSkill = 0;
            SmashSkill = 0;
            Gauge = 0;
            Wins = 0;
            Array.Clear(studied, 0, studied.Length);
        }

        private void ResetCalendar()
        {
            Day = 1;
            ActionsLeft = ActionsPerDay;
            CupDue = false;
        }

        private bool SpendAction()
        {
            if (ActionsLeft == 0)
                return false;
            ActionsLeft--;
            return true;
        }

        private void Charge(int amount) => Gauge = Math.Min(100, Gauge + amount);
    }
}
