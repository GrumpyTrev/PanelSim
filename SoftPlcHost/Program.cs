using Routing;

namespace SoftPlcHost
{
    internal class Program
    {
        private static void Main(string[] _) => new StartUp<Config>().Start();
    }
}
