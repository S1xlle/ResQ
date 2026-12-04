using ResQ.Application.Common;
using ResQ.Infrastructure.Ai;

namespace ResQ.Tests;

public class ReferenceNumberTests
{
    [Fact]
    public void Has_the_right_format() =>
        Assert.Matches(@"^RSQ-20261128-[A-HJ-NP-Z2-9]{4}$", ReferenceNumber.New(new DateTime(2026, 11, 28)));

    [Fact]
    public void Fits_the_database_column() => Assert.True(ReferenceNumber.New(DateTime.UtcNow).Length <= 20);

    [Fact]
    public void Is_random() => Assert.True(Enumerable.Range(0, 50).Select(_ => ReferenceNumber.New(DateTime.UtcNow)).Distinct().Count() > 40);
}

public class DistanceTests
{
    [Fact]
    public void Same_point_is_zero() => Assert.Equal(0, GeoMath.DistanceMeters(25.28, 51.53, 25.28, 51.53), 3);

    [Fact]
    public void One_degree_of_latitude_is_about_111_km() => Assert.InRange(GeoMath.DistanceMeters(25, 51, 26, 51), 111_000, 111_400);

    [Theory]
    [InlineData(25.3755, 51.4890, 25.3760, 51.4893, true)]   // about 60 m
    [InlineData(25.3755, 51.4890, 24.9168, 51.1946, false)]  // far away
    public void Knows_if_two_points_are_within_500_m(double a, double b, double c, double d, bool near) =>
        Assert.Equal(near, GeoMath.DistanceMeters(a, b, c, d) <= 500);
}

public class TextSimilarityTests
{
    [Fact] public void Same_text_is_1() => Assert.Equal(1, TextMatch.Similarity("Big pothole on the road", "big POTHOLE on the road!"));
    [Fact] public void Different_text_is_0() => Assert.Equal(0, TextMatch.Similarity("pothole street", "fire building"));
    [Fact] public void Empty_text_is_0() => Assert.Equal(0, TextMatch.Similarity("", "fire"));
}

public class AiFallbackTests
{
    private static readonly string[] Categories = { "Road Damage", "Electrical Hazards", "Fire or Smoke", "Flooding", "Other" };

    [Theory]
    [InlineData("Large pothole near the university entrance", "Road Damage")]
    [InlineData("Smoke from a building", "Fire or Smoke")]
    [InlineData("A cable is hanging from the pole", "Electrical Hazards")]
    [InlineData("xyz", "Other")]
    public void Picks_a_category(string text, string expected) => Assert.Equal(expected, KeywordFallback.Classify(text, Categories).Category);

    [Fact]
    public void Never_returns_a_category_we_do_not_have() =>
        Assert.Equal("Other", KeywordFallback.Classify("fire", new[] { "Other" }).Category);

    [Theory]
    [InlineData("People trapped inside", "Critical")]
    [InlineData("Fire on the street", "High")]
    [InlineData("Some graffiti", "Low")]
    [InlineData("A bench", "Medium")]
    public void Picks_a_priority(string text, string expected) => Assert.Equal(expected, KeywordFallback.Prioritize(text).Priority);

    [Fact]
    public void Summary_is_short() => Assert.True(KeywordFallback.Summarize("Title", new string('a', 900)).Length <= 200);
}

public class CsvTests
{
    [Fact] public void Quotes_are_doubled() => Assert.Equal("\"a \"\"b\"\", c\"", Csv.Cell("a \"b\", c"));
    [Fact] public void Formulas_are_blocked() => Assert.StartsWith("\"'=", Csv.Cell("=1+1"));
}
