using System.Collections.Generic;
using UnityEngine;

public class RailBlockController : MonoBehaviour
{
    [SerializeField] protected RailBlockController prev1;
    [Space]
    [SerializeField] protected RailBlockController next1;
    [Space]
    [SerializeField] bool occupied = false;
    [SerializeField] List<TrainModel> occupiers = new();
    [SerializeField] protected List<SvetoforBlockController> linkedSvetofors = new();
    [Tooltip("Максимальная скорость на участке в км/ч")][SerializeField] float maxAllowedSpeed = 60f;
    [Tooltip("Флаг отсутствия частоты")][SerializeField] bool isOch = false;

    // Максимальная скорость в м/с.
    public float MaxAllowedSpeed => maxAllowedSpeed / 3.6f;
    public bool IsOch => isOch;
    public bool IsOccupied() => occupied;
    public virtual RailBlockController GetNextBlock() => next1;
    public virtual RailBlockController GetPrevBlock() => prev1;
    public virtual int GetNumberOfFreeNextBlocks() // включая себя
    {
        if (IsOccupied()) return 0;
        RailBlockController nextBlock = next1;
        if (nextBlock == null || nextBlock.IsOccupied()) return 1;
        for (int k = 2; k <= 4; k++)
        {
            nextBlock = nextBlock.GetNextBlock();
            // Debug.Log($"{gameObject.name}: k = {k}, occupied: {nextBlock.IsOccupied()}");
            if (nextBlock == null || nextBlock.IsOccupied()) return k;
        }

        return 4;
    }

    public void AddOccupier(TrainModel occupier)
    {
        if (!occupiers.Contains(occupier))
        {
            occupiers.Add(occupier);
            occupied = true;
            UpdateSvetofors();
            UpdatePreviousBlocks();
        }
    }

    public void RemoveOccupier(TrainModel occupier)
    {
        if (occupiers.Contains(occupier))
        {
            if (occupier is HeadTrainModel htm) htm.ResetRailBlockAllowedSpeed();
            occupiers.Remove(occupier);
        }
        occupied = occupiers.Count > 0;
        UpdateSvetofors();
        UpdatePreviousBlocks();
    }

    public virtual List<RailBlockController> GetPossiblePreviousBlocksList(int depth = 4)
    {
        if (depth == 0 || prev1 == null) return new List<RailBlockController>();
        List<RailBlockController> ppbl = new ();
        if (depth == 1)
        {
            ppbl.Add(prev1);
            return ppbl;
        }
        ppbl = prev1.GetPossiblePreviousBlocksList(depth - 1);
        ppbl.Add(prev1);
        return ppbl;
    }

    public virtual void UpdatePreviousBlocks()
    {
        List<RailBlockController> prevBlocks = GetPossiblePreviousBlocksList();
        foreach (RailBlockController prevBlock in prevBlocks) prevBlock.UpdateSvetofors();
    }

    public virtual void UpdateSvetofors()
    {
        int freeNextBlocks = GetNumberOfFreeNextBlocks();
        Debug.Log($"{gameObject.name}: number of free next blocks = {freeNextBlocks}");
        foreach (SvetoforBlockController svetofor in linkedSvetofors)
        {
            svetofor.SetState(freeNextBlocks);
        }
        foreach (TrainModel tm in occupiers)
        {
            if (tm is HeadTrainModel htm && htm.IsActive())
            {
                htm.SetRailBlockAllowedSpeed(MaxAllowedSpeed, IsOch, GetNextBlock()?.MaxAllowedSpeed, GetNextBlock()?.IsOch);
            }
        }
    }

    private void Start()
    {
        UpdateSvetofors();
    }
}
