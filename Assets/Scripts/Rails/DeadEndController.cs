using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class DeadEndConfiguration
{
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
        
    }
}
