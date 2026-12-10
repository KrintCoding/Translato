namespace Translato.Core;

public static class Edition
{
#if TESTBUILD
    public const string Name = "Translato Test";
    public const string Id = "Translato.Test";
    public const Environment.SpecialFolder MigrateFrom = Environment.SpecialFolder.ApplicationData;
#else
    public const string Name = "Translato";
    public const string Id = "Translato";
    public const Environment.SpecialFolder MigrateFrom = Environment.SpecialFolder.LocalApplicationData;
#endif
}
