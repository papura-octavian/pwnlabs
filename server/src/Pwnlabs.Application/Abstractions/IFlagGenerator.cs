namespace Pwnlabs.Application.Abstractions;
public interface IFlagGenerator
{
    string Generate();
    string Hash(string flag);
}
