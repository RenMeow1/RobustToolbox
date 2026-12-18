using System.Collections.Generic;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

// ReSharper disable once CheckNamespace
namespace Robust.Server.Configuration;

internal sealed partial class ServerNetConfigurationManager
{
    private const int MaxLoggedRejectedNetVarNames = 5;
    private const int MaxLoggedNetVarNameLength = 64;

    private enum ClientNetVarCheck : byte
    {
        Accept,
        Ignore,
        Reject,
    }

    private ClientNetVarCheck CheckClientNetVar(string name, object value)
    {
        if (!_configVars.TryGetValue(name, out var cVar) || !cVar.Registered)
            return ClientNetVarCheck.Reject;

        if ((cVar.Flags & CVar.REPLICATED) == 0 || (cVar.Flags & CVar.SERVER) != 0)
            return ClientNetVarCheck.Reject;

        if ((cVar.Flags & CVar.CLIENT) == 0)
            return ClientNetVarCheck.Ignore;

        if (value.GetType() != cVar.Type)
            return ClientNetVarCheck.Reject;

        return ClientNetVarCheck.Accept;
    }

    private static void AddRejectedNetVarName(ref List<string>? names, string name)
    {
        names ??= new List<string>();
        if (names.Count >= MaxLoggedRejectedNetVarNames)
            return;

        if (name.Length > MaxLoggedNetVarNameLength)
            name = name[..MaxLoggedNetVarNameLength] + "...";

        names.Add(name);
    }

    private void LogRejectedNetVars(INetChannel channel, int count, List<string> names)
        => Sawmill.Warning($"{channel} sent {count} invalid replicated CVars, e.g. '{string.Join("', '", names)}'");
}
