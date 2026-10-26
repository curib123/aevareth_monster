using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Compilation;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEditor.Rendering;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class UnusedInferenceShaderBuildPolicyTests
    {
        private const string PackageRoot = "Packages/com.unity.ai.inference/";
        private const string GraphicsPath = PackageRoot + "Runtime/Core/Resources/Sentis/PixelShaders/Pad.shader";
        private const string ComputePath = PackageRoot + "Runtime/Core/Resources/Sentis/ComputeShaders/ConvGeneric.compute";

        [TestCase(GraphicsPath)]
        [TestCase(ComputePath)]
        public void UnusedInferencePackageShadersHaveEveryCompilationVariantRemoved(string path)
        {
            UnityEngine.Object shader = AssetDatabase.LoadMainAssetAtPath(path);
            Assert.That(shader, Is.Not.Null, "The test exercises an installed package shader.");
            Assert.That(shader is Shader || shader is ComputeShader, Is.True);
            var variants = TwoVariants();
            int removed = (int)Invoke("RemoveUnusedPackageVariants", shader, variants);
            Assert.That(removed, Is.EqualTo(2));
            Assert.That(variants, Is.Empty, "Excluded kernels must never reach the player shader compiler.");
        }

        [TestCase("UI/Default")]
        [TestCase("Aevareth/Elemental Cast")]
        public void ActualUiAndGameShaderVariantsRemainAvailable(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            Assert.That(shader, Is.Not.Null);
            var variants = TwoVariants();
            int removed = (int)Invoke("RemoveUnusedPackageVariants", shader, variants);
            Assert.That(removed, Is.Zero);
            Assert.That(variants.Count, Is.EqualTo(2), "The package exclusion must preserve the game's rendered UI and VFX.");
        }

        [Test]
        public void EditorShaderCallbacksKeepInferenceAvailableToInstalledEditorTools()
        {
            Assert.That(BuildPipeline.isBuildingPlayer, Is.False);
            var graphics = AssetDatabase.LoadAssetAtPath<Shader>(GraphicsPath);
            var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputePath);
            Assert.That(graphics, Is.Not.Null); Assert.That(compute, Is.Not.Null);
            var graphicsVariants = TwoVariants(); var computeVariants = TwoVariants();
            var policy = new UnusedInferenceShaderBuildPolicy();
            policy.OnProcessShader(graphics, default, graphicsVariants);
            policy.OnProcessComputeShader(compute, "ConvGeneric", computeVariants);
            Assert.That(graphicsVariants.Count, Is.EqualTo(2));
            Assert.That(computeVariants.Count, Is.EqualTo(2));
        }

        [Test]
        public void CurrentPlayerUsagePassesWhileInferenceImplementationAndEditorToolsRemainExcluded()
        {
            Assert.DoesNotThrow(() => new UnusedInferenceShaderBuildPolicy().OnPreprocessBuild(null));
        }

        [TestCase("Assets/FutureFeature/brain.onnx")]
        [TestCase("Assets/FutureFeature/brain.sentis")]
        [TestCase("Packages/com.example.game/Runtime/brain.onnx")]
        [TestCase("Packages/com.example.game/Resources/brain.sentis")]
        public void FutureModelFilesRefuseAPlayerBuildInsteadOfShippingWithoutKernels(string assetPath)
        {
            AssertGateRefuses(new[] { assetPath }, Array.Empty<string>(), Array.Empty<string>());
        }

        [Test]
        public void ImportedModelAssetRefusesAPlayerBuildRegardlessOfItsFileExtension()
        {
            AssertGateRefuses(Array.Empty<string>(), Array.Empty<string>(), new[] { "Assets/FutureFeature/model.asset" });
        }

        [Test]
        public void PackageRuntimeModelAssetCannotBypassTheBuildGate()
        {
            AssertGateRefuses(Array.Empty<string>(), Array.Empty<string>(),
                new[] { "Packages/com.example.game/Runtime/brain.asset" });
        }

        [TestCase(PackageRoot + "Runtime/model.onnx")]
        [TestCase("Packages/com.unity.ai.assistant/Editor/model.sentis")]
        [TestCase("Packages/com.example.game/Editor/model.onnx")]
        [TestCase("Packages/com.example.game/Tests/model.onnx")]
        [TestCase("Packages/com.example.game/Samples~/model.sentis")]
        public void PackageEditorToolsAndSamplesRemainOutsideTheRuntimeModelGate(string path)
        {
            Assert.DoesNotThrow(() => Invoke("ValidateRuntimeUsage", new[] { path }, Array.Empty<string>(), new[] { path }));
        }

        [Test]
        public void ActualPlayerPackageSourceResolvesToReadableCompilationInput()
        {
            var assemblies = CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies);
            string input = null;
            foreach (var assembly in assemblies)
                if (assembly.name == "Unity.InputSystem")
                    foreach (string source in assembly.sourceFiles)
                        if (source.Replace('\\', '/').EndsWith("/InputSystem.cs", StringComparison.Ordinal)) input = source;
            Assert.That(input, Is.Not.Null, "Use an actual Player package compilation input.");
            string resolved = (string)Invoke("RuntimeInputPath", input, PackageInfo.GetAllRegisteredPackages());
            Assert.That(resolved, Is.Not.Null, "Package runtime wrappers must be inspected along with Assets sources.");
            Assert.That(File.Exists(resolved), Is.True);
        }

        [Test]
        public void PackageAliasesAndPhysicalPathsResolveToTheSamePlayerInput()
        {
            const string alias = "Packages/com.unity.inputsystem/InputSystem/Unity.InputSystem.asmdef";
            PackageInfo[] packages = PackageInfo.GetAllRegisteredPackages();
            string physical = (string)Invoke("RuntimeInputPath", alias, packages);
            Assert.That(File.Exists(physical), Is.True);
            string fromPhysical = (string)Invoke("RuntimeInputPath", physical, packages);
            Assert.That(Path.GetFullPath(fromPhysical), Is.EqualTo(Path.GetFullPath(physical)));
            Assert.That(Invoke("RuntimeInputPath", PackageRoot + "Runtime/Core/Unity.InferenceEngine.asmdef", packages), Is.Null,
                "The inference package's own implementation must not make every player build self-block.");
        }

        [Test]
        public void ExternalPlayerSourceCannotBypassUsageDetectionByLivingOutsideAssets()
        {
            WithTemporaryCodeFile(".cs", "using Unity.InferenceEngine; class PackageWrapper { }", path =>
            {
                string resolved = (string)Invoke("RuntimeInputPath", path, PackageInfo.GetAllRegisteredPackages());
                Assert.That(resolved, Is.Not.Null);
                AssertGateRefuses(Array.Empty<string>(), new[] { resolved }, Array.Empty<string>());
            });
        }

        [TestCase(".cs", "using Unity.InferenceEngine; class FutureFeature { }")]
        [TestCase(".cs", "using Unity.Sentis; class FutureFeature { }")]
        [TestCase(".asmdef", "{\"name\":\"FutureFeature\",\"references\":[\"Unity.InferenceEngine\"]}")]
        [TestCase(".asmdef", "{\"name\":\"FutureFeature\",\"references\":[\"Unity.Sentis\"]}")]
        public void FutureRuntimeReferencesRefuseAPlayerBuildWithoutWritingProjectAssets(string extension, string contents)
        {
            WithTemporaryCodeFile(extension, contents, path =>
                AssertGateRefuses(Array.Empty<string>(), new[] { path }, Array.Empty<string>()));
        }

        [Test]
        public void RuntimeAssemblyGuidReferenceCannotBypassTheInferenceUsageGate()
        {
            string guid = AssetDatabase.AssetPathToGUID(PackageRoot + "Runtime/Core/Unity.InferenceEngine.asmdef");
            Assert.That(guid, Is.Not.Empty);
            WithTemporaryCodeFile(".asmdef", "{\"name\":\"FutureFeature\",\"references\":[\"GUID:" + guid + "\"]}", path =>
                AssertGateRefuses(Array.Empty<string>(), new[] { path }, Array.Empty<string>()));
        }

        [TestCase("Unity.InferenceEngine")]
        [TestCase("Unity.Sentis")]
        public void ImportedPlayerBinaryInferenceReferencesRefuseTheBuildWithoutLoadingCode(string reference)
        {
            WithTemporaryBinary(reference, path =>
            {
                var failure = Assert.Throws<TargetInvocationException>(() => Invoke("ValidateRuntimeBinaries", (object)new[] { path }));
                Assert.That(failure.InnerException, Is.TypeOf<BuildFailedException>());
            });
        }

        [Test]
        public void ImportedPlayerBinaryWithoutInferenceKeepsBuilding()
        {
            WithTemporaryBinary("System.Runtime", path =>
                Assert.DoesNotThrow(() => Invoke("ValidateRuntimeBinaries", (object)new[] { path })));
        }

        private static List<ShaderCompilerData> TwoVariants() => new List<ShaderCompilerData> { default, default };

        private static object Invoke(string methodName, params object[] arguments) =>
            typeof(UnusedInferenceShaderBuildPolicy).GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, arguments);

        private static void AssertGateRefuses(string[] assets, string[] runtimeFiles, string[] modelAssets)
        {
            var failure = Assert.Throws<TargetInvocationException>(() => Invoke("ValidateRuntimeUsage", assets, runtimeFiles, modelAssets));
            Assert.That(failure.InnerException, Is.TypeOf<BuildFailedException>());
        }

        private static void WithTemporaryCodeFile(string extension, string contents, Action<string> assertion)
        {
            string path = Path.Combine(Path.GetTempPath(), "aevareth-inference-gate-" + Guid.NewGuid().ToString("N") + extension);
            try { File.WriteAllText(path, contents); assertion(path); }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        private static void WithTemporaryBinary(string reference, Action<string> assertion)
        {
            string path = Path.Combine(Path.GetTempPath(), "aevareth-inference-binary-" + Guid.NewGuid().ToString("N") + ".dll");
            try
            {
                var metadata = new MetadataBuilder();
                metadata.AddModule(0, metadata.GetOrAddString("FutureWrapper.dll"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
                metadata.AddAssembly(metadata.GetOrAddString("FutureWrapper"), new Version(1, 0, 0, 0), default, default, default, default);
                metadata.AddAssemblyReference(metadata.GetOrAddString(reference), new Version(1, 0, 0, 0), default, default, default, default);
                var image = new ManagedPEBuilder(new PEHeaderBuilder(imageCharacteristics: Characteristics.Dll),
                    new MetadataRootBuilder(metadata), new BlobBuilder(), flags: CorFlags.ILOnly);
                var bytes = new BlobBuilder(); image.Serialize(bytes);
                File.WriteAllBytes(path, bytes.ToArray());
                assertion(path);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }
}
