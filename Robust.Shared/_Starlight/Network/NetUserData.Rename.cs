// ReSharper disable once CheckNamespace
namespace Robust.Shared.Network;

public sealed partial record NetUserData
{
    private NetUserData(NetUserData original, string userName) : this(original)
    {
        UserName = userName;
    }

    internal NetUserData WithUserName(string userName)
    {
        return new NetUserData(this, userName);
    }
}
