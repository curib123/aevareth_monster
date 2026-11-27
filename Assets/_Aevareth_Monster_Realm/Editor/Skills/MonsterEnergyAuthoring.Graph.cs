using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class MonsterEnergyAuthoring
    {
        public const string GraphPath = Root + "Runtime/UI/Shaders/Skills/MonsterEnergy.shadergraph";

        private static Shader EnsureGraph()
        {
            if (!File.Exists(GraphPath))
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.render-pipelines.universal/package.json");
                string template = File.ReadAllText(Path.Combine(package.resolvedPath, "Editor/ShaderGraph/GraphTemplates/2D/1_2D Sprite Unlit.shadergraph"));
                var original = Regex.Split(template.Trim(), @"\r?\n\s*\r?\n(?=\{)").Select(JObject.Parse).ToList();
                var graph = original[0];
                var blocks = original.Where(o => (string)o["m_Type"] == "UnityEditor.ShaderGraph.BlockNode").ToArray();
                if (blocks.Length != 5) throw new InvalidOperationException("Unexpected installed Sprite Unlit template.");
                var objects = new List<JObject> { graph };
                objects.AddRange(blocks);
                foreach (var block in blocks)
                    objects.AddRange(block["m_Slots"].Select(s => original.Single(o => (string)o["m_ObjectId"] == (string)s["m_Id"])));
                objects.AddRange(original.Where(o => ((string)o["m_Type"]).StartsWith("UnityEditor.Rendering.Universal.ShaderGraph.")));
                var texture = original.Single(o => (string)o["m_Type"] == "UnityEditor.ShaderGraph.Internal.Texture2DShaderProperty");
                texture["m_PerRendererData"] = true;
                texture["useTilingAndOffset"] = false;
                texture["useTexelSize"] = false;
                objects.Add(texture);
                var properties = new JArray(Ref(texture));
                var nodes = new JArray(blocks.Select(Ref));
                var edges = new JArray();
                graph["m_Path"] = "Aevareth";
                graph["m_Keywords"] = new JArray(); graph["m_CategoryData"] = new JArray();
                graph["m_Properties"] = properties; graph["m_Nodes"] = nodes; graph["m_Edges"] = edges;
                var function = Node("CustomFunctionNode", "Monster Energy / rim and aura", 0, 0);
                function["m_SGVersion"] = 1; function["m_SourceType"] = 0;
                function["m_FunctionName"] = "MonsterEnergy";
                function["m_FunctionSource"] = AssetDatabase.AssetPathToGUID(Root + "Runtime/UI/Shaders/Skills/MonsterEnergy.hlsl");
                function["m_FunctionSourceUsePragmas"] = true; function["m_Precision"] = 1;
                AddNode(function);
                AddSlot(function, "Texture2DInputMaterialSlot", 0, "Sprite", false);
                AddSlot(function, "UVMaterialSlot", 1, "UV", false);
                string[] names = { "Primary", "Secondary", "Data", "Motion", "Frame", "Mode" };
                for (int i = 0; i < names.Length; i++)
                {
                    bool scalar = i == 5;
                    string reference = "_Energy" + names[i];
                    var property = (JObject)texture.DeepClone();
                    property["m_ObjectId"] = Guid.NewGuid().ToString("N");
                    property["m_SGVersion"] = 1;
                    property["m_Type"] = "UnityEditor.ShaderGraph.Internal." + (scalar ? "Vector1ShaderProperty" : "Vector4ShaderProperty");
                    property["m_Guid"] = new JObject { ["m_GuidSerialized"] = Guid.NewGuid().ToString() };
                    property["m_Name"] = names[i]; property["m_DefaultReferenceName"] = reference; property["m_OverrideReferenceName"] = reference;
                    property["m_PerRendererData"] = false;
                    property["m_Value"] = scalar ? (JToken)new JValue(0) : new JObject { ["x"] = 1, ["y"] = 1, ["z"] = 1, ["w"] = 1 };
                    foreach (string key in new[] { "isMainTexture", "useTilingAndOffset", "useTexelSize", "m_Modifiable", "m_DefaultType" }) property.Remove(key);
                    objects.Add(property); properties.Add(Ref(property));
                    var node = Node("PropertyNode", names[i], -350, 100 + i * 110); node["m_Property"] = Ref(property); AddNode(node);
                    AddSlot(node, scalar ? "Vector1MaterialSlot" : "Vector4MaterialSlot", 0, "Out", true);
                    AddSlot(function, scalar ? "Vector1MaterialSlot" : "Vector4MaterialSlot", i + 2, names[i], false);
                    Connect(node, 0, function, i + 2);
                }
                var textureNode = Node("PropertyNode", "Sprite Texture", -600, -100); textureNode["m_Property"] = Ref(texture); AddNode(textureNode);
                AddSlot(textureNode, "Texture2DMaterialSlot", 0, "Out", true); Connect(textureNode, 0, function, 0);
                AddSlot(function, "Vector3MaterialSlot", 8, "Color", true);
                AddSlot(function, "Vector1MaterialSlot", 9, "Alpha", true);
                Connect(function, 8, blocks.Single(o => (string)o["m_Name"] == "SurfaceDescription.BaseColor"), 0);
                Connect(function, 9, blocks.Single(o => (string)o["m_Name"] == "SurfaceDescription.Alpha"), 0);
                File.WriteAllText(GraphPath, string.Join("\n\n", objects.Select(o => o.ToString())) + "\n");
                AssetDatabase.ImportAsset(GraphPath, ImportAssetOptions.ForceSynchronousImport);

                void AddNode(JObject node) { objects.Add(node); nodes.Add(Ref(node)); }
                void AddSlot(JObject node, string type, int index, string name, bool output)
                {
                    var slot = new JObject { ["m_SGVersion"] = 0, ["m_Type"] = "UnityEditor.ShaderGraph." + type,
                        ["m_ObjectId"] = Guid.NewGuid().ToString("N"), ["m_Id"] = index, ["m_DisplayName"] = name,
                        ["m_SlotType"] = output ? 1 : 0, ["m_Hidden"] = false, ["m_ShaderOutputName"] = name,
                        ["m_StageCapability"] = 3, ["m_BareResource"] = false };
                    if (type == "UVMaterialSlot") slot["m_Channel"] = 0;
                    objects.Add(slot); ((JArray)node["m_Slots"]).Add(Ref(slot));
                }
                void Connect(JObject from, int fromSlot, JObject to, int toSlot) => edges.Add(new JObject {
                    ["m_OutputSlot"] = new JObject { ["m_Node"] = Ref(from), ["m_SlotId"] = fromSlot },
                    ["m_InputSlot"] = new JObject { ["m_Node"] = Ref(to), ["m_SlotId"] = toSlot } });
            }
            return AssetDatabase.LoadAssetAtPath<Shader>(GraphPath) ?? throw new InvalidOperationException("Monster Energy Shader Graph did not import.");
        }

        private static JObject Ref(JObject value) => new JObject { ["m_Id"] = (string)value["m_ObjectId"] };
        private static JObject Node(string type, string name, int x, int y) => new JObject {
            ["m_SGVersion"] = 0, ["m_Type"] = "UnityEditor.ShaderGraph." + type, ["m_ObjectId"] = Guid.NewGuid().ToString("N"),
            ["m_Name"] = name, ["m_Group"] = new JObject { ["m_Id"] = "" }, ["m_Slots"] = new JArray(),
            ["m_Precision"] = 1, ["m_PreviewExpanded"] = true,
            ["m_DrawState"] = new JObject { ["m_Expanded"] = true, ["m_Position"] = new JObject {
                ["serializedVersion"] = "2", ["x"] = x, ["y"] = y, ["width"] = 220, ["height"] = 160 } } };
    }
}
