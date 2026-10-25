using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class RealmContentAuditBaselineTests
    {
        [Test,Timeout(120000)] public void RepeatedAuthoringAuditStillReportsTheCanonical541NodesAnd556Edges()
        {
            var catalog=RealmAdventureContent.CreateDefaults();
            var maps=RealmAdventureContent.WorldIds.Select(id=>UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/"+id+".asset"))).ToArray();
            try
            {
                foreach(var map in maps)RealmContentBuilder.Configure(map,catalog);
                var counts=maps.ToDictionary(m=>m.Id,m=>new[]{m.Nodes.Length,m.FieldRoutes.Length,m.Routes.Length});
                foreach(var map in maps)RealmContentBuilder.Configure(map,catalog);
                foreach(var map in maps)Assert.That(new[]{map.Nodes.Length,map.FieldRoutes.Length,map.Routes.Length},Is.EqualTo(counts[map.Id]),map.Id);
                var originalType=typeof(RealmContentBuilder).GetNestedType("Original",BindingFlags.NonPublic);
                Assert.That(originalType,Is.Not.Null);
                var dictionary=(IDictionary)Activator.CreateInstance(typeof(System.Collections.Generic.Dictionary<,>).MakeGenericType(typeof(string),originalType));
                foreach(var map in maps)dictionary.Add(map.Id,Activator.CreateInstance(originalType,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{map},null));
                var method=typeof(RealmContentBuilder).GetMethod("CreateAudit",BindingFlags.NonPublic|BindingFlags.Static);Assert.That(method,Is.Not.Null);
                var audit=(RealmContentBuilder.PaceAudit)method.Invoke(null,new object[]{catalog,maps,dictionary});
                Assert.That(audit.realms.Sum(r=>r.nodes),Is.GreaterThan(541),"This fixture intentionally audits already expanded maps.");
                Assert.That(audit.realms.Sum(r=>r.originalNodes),Is.EqualTo(541),"A second build must not relabel its own expansion as original production content.");
                Assert.That(audit.realms.Sum(r=>r.preservedEdges),Is.EqualTo(556));
                Assert.That(audit.realms.Single(r=>r.id=="verdant-reach").originalNodes,Is.EqualTo(42));
                Assert.That(audit.realms.Single(r=>r.id=="tideglass-coast").originalNodes,Is.EqualTo(43));
            }
            finally{foreach(var map in maps)UnityEngine.Object.DestroyImmediate(map);UnityEngine.Object.DestroyImmediate(catalog);}
        }
    }
}
