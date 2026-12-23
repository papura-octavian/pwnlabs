using System.Buffers.Binary;
using System.Net;
using System.Security.Cryptography;

namespace Pwnlabs.Infrastructure.Labs;

public static class LabSubnet
{
    private const int Size = 16;

    /// <summary>A random piece of 16 addresses out of a range such as 10.213.0.0/16.</summary>
    public static string Random(string pool)
    {
        var range = IPNetwork.Parse(pool);
        var pieces = (1L << (32 - range.PrefixLength)) / Size;
        if (pieces < 1) throw new InvalidOperationException($"Labs:NetworkPool '{pool}' is smaller than one network ({Size} addresses).");

        var first = BinaryPrimitives.ReadUInt32BigEndian(range.BaseAddress.GetAddressBytes());
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, first + (uint)(RandomNumberGenerator.GetInt32((int)pieces) * Size));
        return $"{new IPAddress(bytes)}/28";
    }
}
