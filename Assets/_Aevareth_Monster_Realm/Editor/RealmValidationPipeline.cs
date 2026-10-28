namespace Aevareth.Editor
{
    /// <summary>Explicit validation-only authoring order; every delegated builder enforces its own guards.</summary>
    public static class RealmValidationPipeline
    {
        public static void AuthorAll()
        {RealmRulesResourceBuilder.Build();RealmContentBuilder.Build();RealmLevelTuningBuilder.Build();RealmAdventureSceneBuilder.BuildAndRender();StoryDialogueBuilder.Build();}
    }
}
