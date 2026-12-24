using HebrewTaskbarWidget.Services;
using Xunit;

namespace HebrewTaskbarWidget.Tests
{
    public class HebrewDatePickTests
    {
        [Theory]
        [InlineData(5786, 12)]
        [InlineData(5787, 13)]
        public void Months_FollowLeapYear(int year, int count) =>
            Assert.Equal(count, HebrewDatePick.Months(year).Count);

        [Fact]
        public void Resolve_AdarIIInCommonYear_IsAdar() =>
            Assert.Equal(HebrewMonth.Adar, HebrewDatePick.Resolve(5786, HebrewMonth.AdarII, 14).Month);

        [Fact]
        public void Resolve_Day30InShortMonth_Is29() =>
            Assert.Equal(29, HebrewDatePick.Resolve(5787, HebrewMonth.Tevet, 30).Day);

        [Fact]
        public void Resolve_EveryMonthAtBothEdges_IsValid()
        {
            foreach (int year in new[] { HebrewDatePick.MinYear, HebrewDatePick.MaxYear })
            {
                foreach (HebrewMonth month in HebrewDatePick.Months(year))
                {
                    HebrewDate date = HebrewDatePick.Resolve(year, month, 30);
                    Assert.True(CalendarMonthBuilder.IsSupported(HebrewCalendarMath.ToGregorian(date.Year, date.Month, date.Day)));
                }
            }
        }
    }
}
