using CADability;
using CADability.GeoObject;
using System;

namespace YourPluginNamespace
{
    public static class Plugin
    {
        public static void Initialize()
        {
            Console.WriteLine("Plugin инициализирован");
        }

        public static void Terminate()
        {
            Console.WriteLine("Plugin завершён");
        }
    }
}