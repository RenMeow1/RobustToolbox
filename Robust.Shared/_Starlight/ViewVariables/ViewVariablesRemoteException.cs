using System;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.ViewVariables;

public sealed class ViewVariablesRemoteException(string message) : Exception(message);
