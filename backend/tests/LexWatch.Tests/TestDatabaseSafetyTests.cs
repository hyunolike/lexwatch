namespace LexWatch.Tests;

public class TestDatabaseSafetyTests
{
    [Theory]
    [InlineData("Host=remote;Database=lexwatch_agent_test")]
    [InlineData("Host=127.0.0.1;Database=lexwatch")]
    [InlineData("Host=localhost,remote;Database=lexwatch_agent_test")]
    [InlineData("Host=/tmp;Database=lexwatch_agent_test")]
    public void Rejects_unsafe_test_database_before_connecting(string value) =>
        Assert.Throws<ArgumentException>(() => PostgresFixture.ValidateOverride(value));

    [Fact]
    public void Accepts_explicit_isolated_loopback_database() =>
        Assert.Contains("lexwatch_local_test", PostgresFixture.ValidateOverride("Host=127.0.0.1;Database=lexwatch_local_test"));
}
