using Xunit;

namespace CineSeat.Tests;

public class SetupVerificationTests
{
    [Fact]
    public void TestInfrastructure_ShouldBeOperational()
    {
        const string appName = "CineSeat";

        Assert.Equal("CineSeat", appName);
    }
}
