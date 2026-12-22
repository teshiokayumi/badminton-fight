using System;

namespace BadmintonFight
{
    [Serializable]
    internal sealed class SeasonProgress
    {
        [UnityEngine.SerializeField] private bool[] studied = new bool[3];

        public const int DaysPerCup = 10;
        public const int ActionsPerDay = 2;

        [field: UnityEngine.SerializeField] public int Stage { get; private set; }
        [field: UnityEngine.SerializeField] public int Day { get; private set; } = 1;
        [field: UnityEngine.SerializeField] public int ActionsLeft { get; private set; } = ActionsPerDay;
        [field: UnityEngine.SerializeField] public bool CupDue { get; private set; }
        public int DaysLeft => DaysPerCup - Day + 1;
        [field: UnityEngine.SerializeField] public int Experience { get; private set; }
        public int Level => 1 + Experience / 30;
        public int Tier => Level >= 5 ? 2 : Level >= 3 ? 1 : 0;
        [field: UnityEngine.SerializeField] public int StepSkill { get; private set; }
        [field: UnityEngine.SerializeField] public int SmashSkill { get; private set; }
        [field: UnityEngine.SerializeField] public int Gauge { get; private set; }
        [field: UnityEngine.SerializeField] public int Wins { get; private set; }

        public bool IsPlayable => Stage >= 0 && Stage < 3 && Day >= 1 && Day <= DaysPerCup && ActionsLeft >= 0 && ActionsLeft <= ActionsPerDay && studied?.Length == 3;
        public bool IsFinished => Stage == 3 && studied?.Length == 3;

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
