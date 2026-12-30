using System;
using UnityEngine;

// The player's upgrade drafts wait until enough have come together, and then more come at once (Payday). The draft
// screen keeps the count (GameUIController), so it survives a core evolution. Weapon and ship-module drafts don't wait.
[Serializable]
public class SaveDraftsEffect : Effect
{
    [SerializeField, Min(1)] private int waitFor = 5;
    [SerializeField, Min(1)] private int thenGive = 6;

    public int WaitFor => waitFor;
    public int ThenGive => thenGive;
}
