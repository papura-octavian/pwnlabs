using NSubstitute;
using Pwnlabs.Application.Server;

namespace Pwnlabs.Application.Tests.Server;

/// <summary>A server of a known size, for the tests of what runs on it.</summary>
public static class Capacity
{
    public static IServerCapacity Of(int labs = 100, int desktops = 10, long memoryMb = 100_000, ServerUse? use = null)
    {
        var capacity = Substitute.For<IServerCapacity>();
        capacity.GetLimitsAsync().Returns(new ServerLimits(memoryMb, memoryMb, 100, labs, desktops));
        capacity.GetUseAsync().Returns(use ?? new ServerUse(0, 0, 0));
        return capacity;
    }
}
