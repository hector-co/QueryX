using System.Reflection;

namespace QueryX.Tests;

public class ProjectTests
{
    [Fact]
    public void CoreAssemblyCanBeLoaded() => Assert.Equal("QueryX", Assembly.Load("QueryX").GetName().Name);
}