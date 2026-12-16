namespace Pwnlabs.Application.Labs;

public class LabOptions
{
    public int MemoryLimitMb  { get; set; }
    public long PidsLimit { get; set; }
    public double CpuLimit { get; set; }
    public int LifetimeMinutes  { get; set; }
    public int MaxActiveLabsPerUser  { get; set; }
    public int MaxActiveLabsServer { get; set; }
}
