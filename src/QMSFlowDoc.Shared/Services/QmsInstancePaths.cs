namespace QMSFlowDoc.Shared.Services;

public static class QmsInstancePaths
{
    public const string EnvironmentVariable = "QMSFLOWDOC_INSTANCE_ROOT";

    public static string StateDirectory =>
        Environment.GetEnvironmentVariable(EnvironmentVariable) is { Length: > 0 } root
            ? Path.GetFullPath(root)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "QMSFlowDoc");
}
