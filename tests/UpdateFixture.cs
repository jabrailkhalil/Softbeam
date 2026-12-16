using System;
using System.Reflection;

// An isolated, deliberately older executable to exercise replacement while running.
[assembly: AssemblyTitle("Softbeam")]
[assembly: AssemblyProduct("Softbeam")]
[assembly: AssemblyVersion("0.0.1.0")]
[assembly: AssemblyFileVersion("0.0.1.0")]
[assembly: AssemblyInformationalVersion("0.0.1")]
static class UpdateFixture
{
    static void Main()
    {
        Console.WriteLine("ready");
        Console.ReadLine();
    }
}
