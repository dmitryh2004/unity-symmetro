using UnityEngine;
using System.Collections.Generic;

public class JunctionRailBlockController : RailBlockController
{
    [SerializeField] List<RailBlockController> prevBlockControllers = new();
    [SerializeField] List<RailBlockController> nextBlockControllers = new();
    [SerializeField] int currentNextBlock = 0; // 0 - next1, 1..n - sideBlockControllers[nextBlock-1];

    public override RailBlockController GetNextBlock()
    {
        if (currentNextBlock == 0) return next1;
        if (currentNextBlock - 1 >= nextBlockControllers.Count)
        {
            Debug.LogError($"{gameObject.name}: tried to get next block {nextBlockControllers} (available: {nextBlockControllers.Count})");
            return null;
        }
        return nextBlockControllers[currentNextBlock - 1];
    }

    public override List<RailBlockController> GetPossiblePreviousBlocksList(int depth = 4)
    {
        if (depth == 0) return new List<RailBlockController>();
        if (depth == 1) return prevBlockControllers;
        List<RailBlockController> ppbl = new ();

        foreach (RailBlockController pbc in prevBlockControllers)
        {
            if (pbc == null) continue;
            List<RailBlockController> ppbl2 = pbc.GetPossiblePreviousBlocksList(depth - 1);
            foreach (RailBlockController pbc2 in ppbl2)
            {
                if (pbc2 == null) continue;
                ppbl.Add(pbc2);
            }
            ppbl.Add(pbc);
        }

        return ppbl;
    }

    public override int GetNumberOfFreeNextBlocks()
    {
        RailBlockController nextBlock = GetNextBlock();
        return base.GetNumberOfFreeNextBlocks();
    }
}
