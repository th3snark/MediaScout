using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace MediaScout.Helpers
{
    /// <summary>Implemented by the UI test project's services assembly to replace the app's metadata services (no network).</summary>
    public interface IUiTestServices
    {
        void Register(IServiceCollection services);
    }

    /// <summary>
    /// Lets the UI tests (MediaScout.UiTests) swap the metadata services for scripted fakes in the real exe. Inert unless BOTH
    /// MEDIASCOUT_TEST_ROOT (the scratch data root, see <see cref="UserDataLocations"/>) and MEDIASCOUT_TEST_SERVICES (the path
    /// of an assembly holding an <see cref="IUiTestServices"/>) are set, so a normal run never loads anything.
    /// </summary>
    public static class UiTestHooks
    {
        public const string ServicesVariable = "MEDIASCOUT_TEST_SERVICES";

        public static void Apply(IServiceCollection services)
        {
            string? path = Environment.GetEnvironmentVariable(ServicesVariable);
            if (UserDataLocations.TestRoot is null || string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return;
            }

            Assembly assembly = Assembly.LoadFrom(path);
            foreach (Type type in assembly.GetTypes().Where(t => typeof(IUiTestServices).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface))
            {
                ((IUiTestServices)Activator.CreateInstance(type)!).Register(services);
            }
        }
    }
}
