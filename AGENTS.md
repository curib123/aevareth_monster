# Working in Aevareth

- Always commit each small, coherent change with a descriptive commit message after its relevant checks pass.
- Keep every game screen editor-first. Saved Unity scenes and prefabs own fixed UI hierarchies, controls, artwork sockets, overlays and reusable row/card templates. Expose presentation references and tuning in the Inspector.
- Runtime presenters bind gameplay state and callbacks, animate, apply responsive/safe-area layouts, and instantiate or pool authored templates for variable content. Do not build fixed screen trees at runtime or overwrite designer styling during refresh. State-dependent mesh graphics remain supported.
- Extend existing screen and modal owners. Keep Home and Codex monster details shared. Combat, inventory, rewards, progression, navigation and persistence retain their existing C# authority.
- Make structural changes through explicit Editor tools, never import hooks, startup or Play Mode entry. Run broad builders and save-dependent tests in a disposable validation project with the `CodexValidation/AevarethExplorationValidated` identity. Preserve unsaved scenes and real player saves.
- Preserve asset GUIDs, serialized references, monster/world/skill identifiers, gameplay rules and save formats unless the user explicitly requests their change. Include `.meta` files for new Assets files.
- Verify saved scene/prefab bindings and relevant native tests. Distinguish source inspection, EditMode, PlayMode, camera previews and device evidence; do not claim live Editor or device verification without it.
- Keep AI plans and execution notes in ignored `docs/gpt-plans/`. Keep durable project documentation in `docs/`.
- Follow `docs/project-organization.md` for folder ownership and future files. Keep partial classes together, extend canonical owners, and use Git history instead of duplicate revision/redesign copies.
- When a replacement makes a retained file obsolete, record its GUID, replacement, reason and retention condition in `Assets/_Aevareth_Monster_Realm/Editor/Organization/folder-organization.json` and apply the `aevareth-obsolete` asset label through the explicit organization tool. Do not retire active shared helpers or delete compatibility assets based on names alone.
