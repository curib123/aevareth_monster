// Data-only adapters for the headless domain checks. These never compile into the Unity project.
// Rendering, Unity asset import and Unity's native JSON serialization still require Editor tests.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace UnityEngine
{
    public class Object { public string name; public static void DestroyImmediate(Object value) { } }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : ScriptableObject,new() => new T(); }
    public class Sprite : Object { }
    public class TextAsset : Object { public string text; public TextAsset(string value) { text=value; } }
    [AttributeUsage(AttributeTargets.Field)] public sealed class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class HideInInspector : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class TextAreaAttribute : Attribute { public TextAreaAttribute() { } public TextAreaAttribute(int min,int max) { } }
    [AttributeUsage(AttributeTargets.Field)] public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string value) { } }
    [AttributeUsage(AttributeTargets.Field)] public sealed class HeaderAttribute : Attribute { public HeaderAttribute(string value) { } }
    [AttributeUsage(AttributeTargets.Field)] public sealed class RangeAttribute : Attribute { public RangeAttribute(float min,float max) { } }
    [AttributeUsage(AttributeTargets.Field)] public sealed class MinAttribute : Attribute { public MinAttribute(float min) { } }
    [AttributeUsage(AttributeTargets.Class)] public sealed class CreateAssetMenuAttribute : Attribute { public string menuName,fileName; }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType kind) { } }
    public struct Color { public float r,g,b,a; public Color(float r,float g,float b,float a=1) { this.r=r;this.g=g;this.b=b;this.a=a; } public static Color cyan=>new Color(0,1,1); }
    public struct Vector2
    {
        public float x,y;
        public Vector2(float x,float y) { this.x=x;this.y=y; }
        public static Vector2 zero=>default;
        public float sqrMagnitude=>x*x+y*y;
        public static Vector2 operator -(Vector2 a,Vector2 b)=>new Vector2(a.x-b.x,a.y-b.y);
        public static bool operator ==(Vector2 a,Vector2 b)=>a.x==b.x&&a.y==b.y;
        public static bool operator !=(Vector2 a,Vector2 b)=>!(a==b);
        public static Vector2 Scale(Vector2 a,Vector2 b)=>new Vector2(a.x*b.x,a.y*b.y);
        public override bool Equals(object value)=>value is Vector2 other&&this==other;
        public override int GetHashCode()=>HashCode.Combine(x,y);
    }
    public static class Mathf
    {
        public static int Clamp(int value,int min,int max)=>Math.Clamp(value,min,max);
        public static int Max(int a,int b)=>Math.Max(a,b);
        public static float Abs(float value)=>Math.Abs(value);
    }
    public static class Resources
    {
        public static string Root;
        private static readonly Dictionary<string,Object> Registered=new Dictionary<string,Object>(StringComparer.Ordinal);
        public static void Register(string path,Object value)=>Registered[path]=value;
        public static T Load<T>(string path) where T : Object
        {
            if(Registered.TryGetValue(path,out var value))return value as T;
            string file=Path.Combine(Root??"",path+".json");
            return typeof(T)==typeof(TextAsset)&&File.Exists(file)?new TextAsset(File.ReadAllText(file)) as T:null;
        }
    }
    public static class JsonUtility
    {
        private static JsonSerializerOptions Options(bool pretty)
        {
            var resolver=new DefaultJsonTypeInfoResolver();
            resolver.Modifiers.Add(info=>
            {
                if(info.Kind!=JsonTypeInfoKind.Object)return;
                info.Properties.Clear();
                if(!info.Type.IsAbstract)info.CreateObject=()=>Activator.CreateInstance(info.Type,true);
                foreach(var field in info.Type.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic))
                {
                    if(field.IsInitOnly||field.IsStatic||!field.IsPublic&&field.GetCustomAttribute<SerializeField>()==null)continue;
                    var property=info.CreateJsonPropertyInfo(field.FieldType,field.Name);
                    property.Get=field.GetValue;property.Set=field.SetValue;info.Properties.Add(property);
                }
            });
            return new JsonSerializerOptions{TypeInfoResolver=resolver,WriteIndented=pretty};
        }
        public static T FromJson<T>(string json)=>JsonSerializer.Deserialize<T>(json,Options(false));
        public static string ToJson(object value,bool pretty=false)=>JsonSerializer.Serialize(value,value.GetType(),Options(pretty));
    }
}
namespace UnityEngine.Serialization
{
    [AttributeUsage(AttributeTargets.Field,AllowMultiple=true)]
    public sealed class FormerlySerializedAsAttribute : Attribute { public FormerlySerializedAsAttribute(string name) { } }
}
