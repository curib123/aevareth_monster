using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEditor.Rendering;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// The game has no runtime inference models or calls. Keep the installed Editor tools intact,
    /// but exclude their unused inference kernels from player shader compilation.
    /// </summary>
    public sealed class UnusedInferenceShaderBuildPolicy : IPreprocessBuildWithReport,
        IPreprocessShaders, IPreprocessComputeShaders, IPostprocessBuildWithReport
    {
        private const string PackageRoot = "Packages/com.unity.ai.inference/";
        private static int _graphicsVariants;
        private static int _computeVariants;
        private static BuildReport _playerBuildReport;

        [Serializable]
        private sealed class AssemblyDefinition
        {
            public string[] references = Array.Empty<string>();
        }

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            _playerBuildReport = null;
            PackageInfo[] packages = PackageInfo.GetAllRegisteredPackages();
            var runtimeFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var runtimeBinaries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var assembly in CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies))
            {
                foreach (string source in assembly.sourceFiles)
                {
                    string input = RuntimeInputPath(source, packages);
                    if (input != null) runtimeFiles.Add(input);
                }
                string definition = RuntimeInputPath(CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(assembly.name), packages);
                if (definition != null) runtimeFiles.Add(definition);
                foreach (string reference in assembly.compiledAssemblyReferences)
                {
                    if (ImportedAssetPath(reference, packages) == null) continue;
                    string input = RuntimeInputPath(reference, packages);
                    if (input != null) runtimeBinaries.Add(input);
                }
            }

            string[] projectAssets = AssetDatabase.GetAllAssetPaths();
            // Global search includes package assets; runtime eligibility below excludes Editor tooling and samples.
            string[] models = AssetDatabase.FindAssets("t:ModelAsset")
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            ValidateRuntimeUsage(projectAssets, runtimeFiles, models);
            ValidateRuntimeBinaries(runtimeBinaries);
            _graphicsVariants = _computeVariants = 0;
            _playerBuildReport = report;
        }

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (IsValidatedPlayerBuild)
                _graphicsVariants += RemoveUnusedPackageVariants(shader, data);
        }

        public void OnProcessComputeShader(ComputeShader shader, string kernelName, IList<ShaderCompilerData> data)
        {
            if (IsValidatedPlayerBuild)
                _computeVariants += RemoveUnusedPackageVariants(shader, data);
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            _playerBuildReport = null;
            Debug.Log($"Excluded unused inference package variants from player build: {_graphicsVariants} graphics, {_computeVariants} compute. Editor inference resources remain installed.");
        }

        // isBuildingPlayer also covers AssetBundles. A live player report keeps those and Editor imports intact.
        private static bool IsValidatedPlayerBuild => BuildPipeline.isBuildingPlayer && _playerBuildReport != null &&
            _playerBuildReport.summary.buildType == BuildType.Player && _playerBuildReport.summary.result == BuildResult.Unknown;

        private static int RemoveUnusedPackageVariants(UnityEngine.Object shader, IList<ShaderCompilerData> data)
        {
            if (!AssetDatabase.GetAssetPath(shader).StartsWith(PackageRoot, StringComparison.Ordinal)) return 0;
            int removed = data.Count;
            data.Clear();
            return removed;
        }

        private static string ImportedAssetPath(string path, PackageInfo[] packages)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string normalized = path.Replace('\\', '/');
            if (normalized.StartsWith("Assets/", StringComparison.Ordinal) ||
                normalized.StartsWith("Packages/", StringComparison.Ordinal)) return normalized;
            normalized = Path.GetFullPath(path).Replace('\\', '/');
            string assetsRoot = Application.dataPath.Replace('\\', '/') + "/";
            if (normalized.StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase))
                return "Assets/" + normalized.Substring(assetsRoot.Length);
            foreach (var package in packages)
            {
                string root = package.resolvedPath.Replace('\\', '/').TrimEnd('/') + "/";
                if (normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    return "Packages/" + package.name + "/" + normalized.Substring(root.Length);
            }
            return null;
        }

        private static string RuntimeInputPath(string path, PackageInfo[] packages)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string assetPath = ImportedAssetPath(path, packages);
            if (assetPath != null && assetPath.StartsWith(PackageRoot, StringComparison.Ordinal)) return null;
            if (assetPath != null && assetPath.StartsWith("Packages/", StringComparison.Ordinal))
            {
                foreach (var package in packages)
                {
                    string root = "Packages/" + package.name + "/";
                    if (assetPath.StartsWith(root, StringComparison.Ordinal))
                        return Path.Combine(package.resolvedPath, assetPath.Substring(root.Length));
                }
                throw new BuildFailedException("Cannot resolve player compilation input: " + path);
            }
            // Inputs come from Unity's actual player compilation, including generated/external sources.
            return Path.GetFullPath(path);
        }

        private static bool IsRuntimeModelAsset(string path)
        {
            if (path.StartsWith("Assets/", StringComparison.Ordinal)) return true;
            if (!path.StartsWith("Packages/", StringComparison.Ordinal) ||
                path.StartsWith(PackageRoot, StringComparison.Ordinal)) return false;
            string[] segments = path.Split('/');
            return !segments.Skip(2).Any(segment => segment.Equals("Editor", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("Tests", StringComparison.OrdinalIgnoreCase) || segment.Equals("Tests~", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("Samples", StringComparison.OrdinalIgnoreCase) || segment.Equals("Samples~", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("Documentation~", StringComparison.OrdinalIgnoreCase));
        }

        private static void ValidateRuntimeUsage(IEnumerable<string> projectAssets,
            IEnumerable<string> runtimeFiles, IEnumerable<string> modelAssets)
        {
            foreach (string path in projectAssets)
            {
                if (!IsRuntimeModelAsset(path)) continue;
                string extension = Path.GetExtension(path);
                if (extension.Equals(".onnx", StringComparison.OrdinalIgnoreCase) ||
                    extension.Equals(".sentis", StringComparison.OrdinalIgnoreCase)) RefuseInferenceUse(path);
            }
            foreach (string path in modelAssets)
                if (IsRuntimeModelAsset(path)) RefuseInferenceUse(path);
            foreach (string path in runtimeFiles)
            {
                string contents = File.ReadAllText(path);
                if (contents.Contains("Unity.InferenceEngine") || contents.Contains("Unity.Sentis"))
                    RefuseInferenceUse(path);
                if (!Path.GetExtension(path).Equals(".asmdef", StringComparison.OrdinalIgnoreCase)) continue;
                var definition = JsonUtility.FromJson<AssemblyDefinition>(contents);
                foreach (string reference in definition.references ?? Array.Empty<string>())
                {
                    if (reference.StartsWith("GUID:", StringComparison.Ordinal) &&
                        AssetDatabase.GUIDToAssetPath(reference.Substring(5)).StartsWith(PackageRoot, StringComparison.Ordinal))
                        RefuseInferenceUse(path);
                }
            }
        }

        private static void ValidateRuntimeBinaries(IEnumerable<string> paths)
        {
            foreach (string path in paths)
            {
                using (var stream = File.OpenRead(path))
                using (var image = new PEReader(stream))
                {
                    if (!image.HasMetadata) continue;
                    MetadataReader metadata = image.GetMetadataReader();
                    foreach (var handle in metadata.AssemblyReferences)
                    {
                        string name = metadata.GetString(metadata.GetAssemblyReference(handle).Name);
                        if (name == "Unity.InferenceEngine" || name.StartsWith("Unity.InferenceEngine.", StringComparison.Ordinal) ||
                            name == "Unity.Sentis" || name.StartsWith("Unity.Sentis.", StringComparison.Ordinal)) RefuseInferenceUse(path);
                    }
                }
            }
        }

        private static void RefuseInferenceUse(string path)
        {
            throw new BuildFailedException("Runtime inference usage requires revising UnusedInferenceShaderBuildPolicy before building. " +
                "Its package shaders are currently excluded because the game has no runtime inference. Found: " + path);
        }
    }
}
