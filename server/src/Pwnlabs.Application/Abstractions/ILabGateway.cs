namespace Pwnlabs.Application.Abstractions;

/// <summary>
/// The platform's own door to the labs. Containers publish their port on this machine only;
/// the gateway listens on the address students use and lets in only those who may enter the lab.
/// </summary>
public interface ILabGateway
{
    /// <summary>Opens a lab to its owner and returns the port students connect to.</summary>
    /// <param name="containerPort">Port on 127.0.0.1 where Docker published the lab.</param>
    /// <param name="publicPort">The port to use again after a restart; null picks a free one.</param>
    int Open(Guid labId, Guid ownerId, int containerPort, int? publicPort = null);

    /// <summary>Closes the port and every open connection. Does nothing for an unknown lab.</summary>
    void Close(Guid labId);
}
