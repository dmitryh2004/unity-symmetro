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
        TrainModel model = tjr.GetModel();
        float splineDirectionSign = model.GetSplineDirectionSign();
        if (oneDirectional)
        {
            Debug.Log($"{gameObject.name}: forward = {transform.forward}, other forward = {other.transform.forward}, dot = {Vector3.Dot(transform.forward, other.transform.forward)}, spline direction sign = {splineDirectionSign}");
            if ((Vector3.Dot(transform.forward, other.transform.forward) * splineDirectionSign) <= 0f) return;
        }
        if (input)
        {
            Debug.Log($"{gameObject.name}: adding occupier");
            linkedRailBlock.AddOccupier(model);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.transform.TryGetComponent(out TrainJunctionRegister tjr)) return;
        TrainModel model = tjr.GetModel();
        float splineDirectionSign = model.GetSplineDirectionSign();
        if (oneDirectional)
        {
            Debug.Log($"{gameObject.name}: forward = {transform.forward}, other forward = {other.transform.forward}, dot = {Vector3.Dot(transform.forward, other.transform.forward)}, spline direction sign = {splineDirectionSign}");
            if ((Vector3.Dot(transform.forward, other.transform.forward) * splineDirectionSign) <= 0f) return;
        }
        if (output)
        {
            Debug.Log($"{gameObject.name}: removing occupier");
            linkedRailBlock.RemoveOccupier(model);
        }
    }
}
