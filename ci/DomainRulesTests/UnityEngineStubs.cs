using System;

namespace UnityEngine
{
    // Minimal attribute shim so the plain C# domain test can compile this
    // Unity-serializable class without pulling Unity assemblies into CI.
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute
    {
    }
}
