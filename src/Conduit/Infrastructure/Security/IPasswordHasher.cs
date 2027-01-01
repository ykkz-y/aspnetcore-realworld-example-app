using System.Threading.Tasks;

namespace Conduit.Infrastructure.Security;

public interface IPasswordHasher
{
    public Task<byte[]> Hash(string password, byte[] salt);

    public Task<bool> Verify(string password, byte[] salt, byte[] hash);

    public bool NeedsRehash(byte[] hash);
}
