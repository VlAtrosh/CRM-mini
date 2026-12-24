using System.Reflection;
using MiniCrm.Middleware;
using Xunit;

namespace MiniCrm.Tests;

public class IpRoleTests
{
    [Theory]
    [InlineData("::ffff:127.0.0.1", "127.0.0.1")]
    [InlineData("::1", "::1")]
    [InlineData("192.168.4.25", "192.168.4.25")]
    [InlineData(null, "unknown")]
    public void Normalize_HandlesIpv4MappedAndNull(string? raw, string expected)
    {
        var method = typeof(IpRoleMiddleware)
            .GetMethod("Normalize", BindingFlags.NonPublic | BindingFlags.Static);
        var result = (string)method!.Invoke(null, new object?[] { raw })!;
        Assert.Equal(expected, result);
    }
}