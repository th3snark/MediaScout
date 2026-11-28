using System;

namespace MediaScoutUtils
{
    internal class ResourceHelper
    {
        internal static System.IO.Stream GetResourceStream(Type type, string name)
        {
            System.IO.Stream? resourceStream = type.Assembly.GetManifestResourceStream(type, name);
            if (resourceStream == null)
            {
                throw new Exception(String.Format("GetManifestResourceStream() returned a null stream on '{0}.{1}'. All resource names are case-sensitive and the Build Action should be set to 'Embedded Resource'.", type.Namespace, name));
            }
            else
            {
                return resourceStream;
            }
        }
    }
}
