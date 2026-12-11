using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class DeadEndConfiguration
{
    public string description;
    public List<int> junctionsState = new();
    public List<int> svetoforStates = new();
}

public class DeadEndController : MonoBehaviour
{
    [SerializeField] List<RailJunction> junctions = new();
    [SerializeField] List<SvetoforBlockController> svetofors = new();
    [SerializeField] int currentConfiguration = 0;
    [SerializeField] List<DeadEndConfiguration> configurations = new();

    private void Start()
    {
        ApplyConfiguration(currentConfiguration);
    }

    private bool CanChangeConfiguration()
    {
        bool a = true;
        for (int i = 0; i < junctions.Count; i++)
        {
            a = a && !junctions[i].IsOccupied;
        }
        return a;
    }

    private void ApplyConfiguration(int number)
    {
        if (!CanChangeConfiguration()) return;

        DeadEndConfiguration configuration = configurations[number];
        for (int i = 0; i < junctions.Count; i++)
        {
            junctions[i].TrySwitchJunction(configuration.junctionsState[i]);
        }
        for (int i = 0; i < svetofors.Count; i++)
        {
            svetofors[i].SetState(configuration.svetoforStates[i]);
        }
    }
}
