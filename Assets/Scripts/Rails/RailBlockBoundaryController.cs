using UnityEngine;
using UnityEngine.Splines;

public class RailBlockBoundaryController : MonoBehaviour
{
    [SerializeField] RailBlockController linkedRailBlock;
    [SerializeField] bool input = false, output = false;

    [Tooltip("≈сли включен, то блок будет регистрировать проход только в одну сторону (если dot(forward вагона, forward блока) > 0)")]
    [SerializeField] bool oneDirectional = false;

    [SerializeField] float splinePosition;
    [SerializeField] SplineContainer attachedSpline;

    private void Start()
    {
        
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.transform.TryGetComponent(out TrainJunctionRegister tjr)) return;
        if (oneDirectional)
        {
            if (Vector3.Dot(transform.forward, other.transform.forward) <= 0f) return;
        }
        if (input)
        {
            TrainModel model = tjr.GetModel();
            linkedRailBlock.AddOccupier(model);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.transform.TryGetComponent(out TrainJunctionRegister tjr)) return;
        if (oneDirectional)
        {
            if (Vector3.Dot(transform.forward, other.transform.forward) <= 0f) return;
        }
        if (output)
        {
            TrainModel model = tjr.GetModel();
            linkedRailBlock.RemoveOccupier(model);
        }
    }
}
