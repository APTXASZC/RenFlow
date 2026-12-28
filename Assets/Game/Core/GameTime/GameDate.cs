using System;
using System.Globalization;

namespace Nindoryu.Core.GameTime
{
    /// <summary>
    /// 忍界标准历法（固定 30 日/月、12 月/年、360 日/年），以 TotalDays 为单一事实来源。
    /// </summary>
    public readonly struct GameDate : IEquatable<GameDate>, IComparable<GameDate>
    {
        public const int DaysPerMonth = 30;
        public const int MonthsPerYear = 12;
        public const int DaysPerYear = DaysPerMonth * MonthsPerYear;

        public long TotalDays { get; }

        public int Year => (int)(TotalDays / DaysPerYear) + 1;
        public int Month => (int)((TotalDays % DaysPerYear) / DaysPerMonth) + 1;
        public int Day => (int)(TotalDays % DaysPerMonth) + 1;

        public bool IsMonthStart => Day == 1;
        public bool IsYearStart => Month == 1 && Day == 1;

        public GameDate(long totalDays)
        {
            if (totalDays < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalDays), "TotalDays cannot be negative.");
            }

            TotalDays = totalDays;
        }

        public static GameDate FromYmd(int year, int month, int day)
        {
            if (year < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(year), "Year must be >= 1.");
            }
            if (month < 1 || month > MonthsPerYear)
            {
                throw new ArgumentOutOfRangeException(nameof(month), "Month must be between 1 and 12.");
            }
            if (day < 1 || day > DaysPerMonth)
            {
                throw new ArgumentOutOfRangeException(nameof(day), "Day must be between 1 and 30.");
            }

            long total = ((long)(year - 1) * DaysPerYear) + ((month - 1) * DaysPerMonth) + (day - 1);
            return new GameDate(total);
        }

        public GameDate AddDays(long days)
        {
            return new GameDate(TotalDays + days);
        }

        public int CalculateAgeYears(long birthDay)
        {
            if (TotalDays <= birthDay)
            {
                return 0;
            }

            return (int)((TotalDays - birthDay) / DaysPerYear);
        }

        public bool Equals(GameDate other) => TotalDays == other.TotalDays;
        public override bool Equals(object obj) => obj is GameDate other && Equals(other);
        public override int GetHashCode() => TotalDays.GetHashCode();
        public int CompareTo(GameDate other) => TotalDays.CompareTo(other.TotalDays);

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "Y{0:D3}-M{1:D2}-D{2:D2}", Year, Month, Day);
        }

        public static bool operator ==(GameDate left, GameDate right) => left.Equals(right);
        public static bool operator !=(GameDate left, GameDate right) => !left.Equals(right);
        public static bool operator <(GameDate left, GameDate right) => left.TotalDays < right.TotalDays;
        public static bool operator >(GameDate left, GameDate right) => left.TotalDays > right.TotalDays;
    }
}
