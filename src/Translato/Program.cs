namespace Translato;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (!App.ClaimSingleInstance()) return;
        XamlGeneratedProgram.XamlGeneratedMain();
    }
}
