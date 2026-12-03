using System;
using GoFootLoader.Api;

namespace GoFootPatrocinios;

internal static class ModLogger
{
    private static IModLogger? _log;

    public static void Attach(IModLogger logger) => _log = logger;

    public static void Info(string message) => _log?.Info(message);

    public static void Warn(string message) => _log?.Warn(message);

    public static void Error(string message, Exception? ex = null) => _log?.Error(message, ex);
}
