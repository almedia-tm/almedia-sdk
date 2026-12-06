using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AlmediaSDK.Editor
{
    [InitializeOnLoad]
    internal sealed class TmpShaderUpdate : IPreprocessBuildWithReport
    {
        internal enum Outcome { Unchanged, Updated, Edited }

        internal const string ShaderGuid = "68e6db2ebdc24f95958faec2be5558d6";

        private const string Stock2022Sha256 = "bbae422625f31bfa560ac5ce44c402fafd16dba55d496c6279ca985b652b58bf";
        private const string OldLayoutRead = "texcoord1.y";
        private const string EssentialResources = "Package Resources/TMP Essential Resources.unitypackage";
        private const string WarnedKey = "Almedia.TmpShaderUpdate.Warned";

        private static readonly string[] TmpPackages = { "com.unity.ugui", "com.unity.textmeshpro" };

        public int callbackOrder => 0;

        static TmpShaderUpdate()
        {
            EditorApplication.delayCall += Run;
        }

        public void OnPreprocessBuild(BuildReport report) => Run();

        private static void Run()
        {
            var shader = AssetDatabase.GUIDToAssetPath(ShaderGuid);
            try
            {
                if (string.IsNullOrEmpty(shader) || !shader.StartsWith("Assets/", StringComparison.Ordinal)) return;

                var resources = EssentialResourcesPackage();
                if (resources == null) return;

                switch (Update(shader, resources))
                {
                    case Outcome.Updated:
                        AssetDatabase.ImportAsset(shader, ImportAssetOptions.ForceUpdate);
                        Debug.Log($"[Almedia] Updated {shader} to the version the installed TextMesh Pro ships. " +
                                  "The version imported on Unity 2022.3 draws no text on this Unity version, " +
                                  "including in the Almedia popups. Nothing else was changed.");
                        break;
                    case Outcome.Edited:
                        if (SessionState.GetBool(WarnedKey, false)) break;
                        SessionState.SetBool(WarnedKey, true);
                        Debug.LogWarning($"[Almedia] {shader} is the version imported on Unity 2022.3 with your own " +
                                         "changes, so the SDK did not update it. On this Unity version it draws no text, " +
                                         "including in the Almedia popups. Re-import it with Window > TextMeshPro > " +
                                         "Import TMP Essential Resources, then apply your changes again.");
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Almedia] Could not check {shader} for the Unity 2022.3 version: {e.Message}");
            }
        }

        internal static Outcome Update(string shaderPath, string essentialResourcesPath)
        {
            var current = ReadEntry(essentialResourcesPath, ShaderGuid + "/asset");
            if (current == null) return Outcome.Unchanged;

            var currentHash = Sha256WithoutCarriageReturns(current);
            if (currentHash == Stock2022Sha256) return Outcome.Unchanged;

            var project = File.ReadAllBytes(shaderPath);
            var projectHash = Sha256WithoutCarriageReturns(project);
            if (projectHash == currentHash) return Outcome.Unchanged;

            if (projectHash == Stock2022Sha256)
            {
                File.WriteAllBytes(shaderPath, current);
                return Outcome.Updated;
            }

            return Encoding.UTF8.GetString(project).Contains(OldLayoutRead) ? Outcome.Edited : Outcome.Unchanged;
        }

        private static string EssentialResourcesPackage()
        {
            foreach (var package in TmpPackages)
            {
                var path = Path.Combine(Path.GetFullPath("Packages/" + package), EssentialResources);
                if (File.Exists(path)) return path;
            }

            return null;
        }

        private static string Sha256WithoutCarriageReturns(byte[] bytes)
        {
            var text = Encoding.UTF8.GetString(bytes).Replace("\r", "");
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
            var hex = new StringBuilder(hash.Length * 2);
            foreach (var b in hash) hex.Append(b.ToString("x2"));
            return hex.ToString();
        }

        private static byte[] ReadEntry(string unitypackage, string entryName)
        {
            using var gzip = new GZipStream(File.OpenRead(unitypackage), CompressionMode.Decompress);
            var header = new byte[512];
            while (ReadExactly(gzip, header, header.Length))
            {
                var name = Field(header, 0, 100);
                if (name.Length == 0) return null;

                var size = Convert.ToInt64(Field(header, 124, 12).Trim(), 8);
                if (name.TrimStart('.', '/') == entryName)
                {
                    var data = new byte[size];
                    return ReadExactly(gzip, data, data.Length) ? data : null;
                }

                if (!Skip(gzip, (size + 511) & ~511L)) return null;
            }

            return null;
        }

        private static string Field(byte[] header, int offset, int length)
        {
            var end = Array.IndexOf(header, (byte)0, offset, length);
            return Encoding.ASCII.GetString(header, offset, (end < 0 ? offset + length : end) - offset);
        }

        private static bool ReadExactly(Stream stream, byte[] buffer, int count)
        {
            var read = 0;
            while (read < count)
            {
                var n = stream.Read(buffer, read, count - read);
                if (n == 0) return false;
                read += n;
            }

            return true;
        }

        private static bool Skip(Stream stream, long count)
        {
            var buffer = new byte[8192];
            while (count > 0)
            {
                var n = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, count));
                if (n == 0) return false;
                count -= n;
            }

            return true;
        }
    }
}
