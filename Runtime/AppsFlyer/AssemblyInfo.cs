using System.Runtime.CompilerServices;
using UnityEngine.Scripting;

[assembly: InternalsVisibleTo("AlmediaSDK.Tests.AppsFlyer")]
// Nothing references this assembly, so without this IL2CPP strips it and Register never runs.
[assembly: AlwaysLinkAssembly]
