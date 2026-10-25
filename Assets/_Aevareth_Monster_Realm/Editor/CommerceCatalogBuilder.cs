using System;
using System.IO;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;
namespace Aevareth.Editor
{
    public static class CommerceCatalogBuilder
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        public static void Build() { RealmRulesResourceBuilder.Build(); }
    }
}
