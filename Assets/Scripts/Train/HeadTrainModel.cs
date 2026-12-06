using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

public class HeadTrainModel : TrainModel
{
    [Header("Rail blocks")]
    [SerializeField] float railBlockAllowedSpeed = 25f;
    [SerializeField] bool isOch = false;
    [SerializeField] float? nextRailBlockAllowedSpeed = null;
    [SerializeField] bool? nextIsOch = null;

    [Header("Head part management")]
    [SerializeField] bool active;
    bool initialized = false;
    [SerializeField] bool lightsEnabled;
    [SerializeField] bool forceInitializeVagons = false;
    [SerializeField] List<LightRenderController> headLights = new ();
    [SerializeField] List<LightEmissivePartController> headLightControllers = new ();
    [SerializeField] List<LightEmissivePartController> upperHeadLightControllers = new ();

    [SerializeField] TrainEngine engine;
    [SerializeField] TrainLampController cabinLight;
    [SerializeField] ControlPanelController controlPanelController;
    bool cabinLightEnabled = false;

    [SerializeField] public List<TrainModel> chainedVagons = new();

    private List<PathPoint> pathHistory = new List<PathPoint>();
    private PathPoint _latestLivePoint;
    private float totalDrivenDistance = 0f;

    // dead end processing
    [SerializeField] private bool isDeadEnd = false;
    [SerializeField] private bool beginIsDeadEnd = false;
    [SerializeField] private bool endIsDeadEnd = false;
    [SerializeField] private float deadEndPosition = -1f;

    [Header("Настройки оптимизации истории")]
    [Tooltip("Записывать точку, если поезд проехал это расстояние (в метрах)")]
    [SerializeField] private float recordingDistanceStep = 0.25f;

    [Tooltip("Записывать точку, если поезд повернулся на этот угол (в градусах)")]
    [SerializeField] private float recordingAngleStep = 2.0f;

    [Header("Head panel")]
    [SerializeField] SpeedController speedController;

    protected override void Init()
    {
        base.Init();
        SetActive(active);
        if (forceInitializeVagons)
        {
            InitializeVagons();
        }
    }

    public void SetRailBlockAllowedSpeed(float speed, bool och, float? nextSpeed = null, bool? nextOch = null)
    {
        railBlockAllowedSpeed = speed;
        nextRailBlockAllowedSpeed = nextSpeed;
        isOch = och;
        nextIsOch = nextOch;
        controlPanelController.UpdateSpeedSvetodiods(och, speed, nextOch, nextSpeed);
    }

    public void ResetRailBlockAllowedSpeed() => railBlockAllowedSpeed = 25f;

    public float GetRailBlockAllowedSpeed() => railBlockAllowedSpeed;

    public override void InitializeCurrentSpline()
    {
        base.InitializeCurrentSpline();

        if (rail.TryGetComponent(out RailDeadEnd deadEnd))
        {
            isDeadEnd = true;
            float threshold = deadEnd.DeadEndThreshold;
            beginIsDeadEnd = deadEnd.BeginIsDeadEnd;
            endIsDeadEnd = deadEnd.EndIsDeadEnd;

            if (beginIsDeadEnd)
            {
                deadEndPosition = threshold;
            }
            else if (endIsDeadEnd)
            {
                deadEndPosition = currentSplineLength - threshold;
            }
        }
        else
        {
            isDeadEnd = false;
        }
    }

    /// <summary>
    /// Вспомогательный метод для получения продольного смещения передней тележки от центра вагона (без учета высоты Y).
    /// </summary>
    private float GetFrontBogieForwardOffset(TrainModel vagon)
    {
        Transform headWheels = vagon.GetHeadWheelsCheckInvert().transform;
        if (headWheels == null) return 0f;

        // Переводим позицию тележки в локальные координаты вагона и берем продольную ось Z
        Vector3 localBogiePos = vagon.transform.InverseTransformPoint(headWheels.position);
        return Mathf.Abs(localBogiePos.z);
    }

    private void InitializeVagons()
    {
        if (rail == null || rail.Spline == null) return;
        initialized = false;

        currentSpline = rail.Spline;

        // отключаем EntityAttachmentZone на время инициализации, чтобы игрок не дергался
        EntityAttachmentZone eaz = GetComponentInChildren<EntityAttachmentZone>();
        eaz.SetActive(false);

        // сохраняем позиции всех сущностей в entity attachment zone
        eaz.SaveEntityPositions();

        InitializeCurrentSpline();

        ResetHistory();
        totalDrivenDistance = 0f;
        var native = new NativeSpline(currentSpline);

        float totalTrainLength = 0f;
        foreach (TrainModel vagon in chainedVagons)
        {
            if (vagon != this) totalTrainLength += vagonSpacing;
        }
        // Запас длины истории на базу последнего вагона и смещение головной тележки
        totalTrainLength += 25f;

        float initStep = 0.2f;
        float headDirectionSign = GetSplineDirectionSign();
        float historyDirectionModifier = IsInvertRotation() ? 1f : -1f;

        int stepsCount = Mathf.CeilToInt(totalTrainLength / initStep);

        // Генерируем историю путей назад от текущей позиции передней тележки головного вагона
        for (int i = stepsCount; i >= 0; i--)
        {
            float d = i * initStep * historyDirectionModifier;
            float splineDist = currentSplineDistance + (d * headDirectionSign);

            if (native.Closed)
            {
                float length = native.GetLength();
                splineDist = (splineDist % length + length) % length;
            }
            else
            {
                splineDist = Mathf.Clamp(splineDist, 0f, native.GetLength());
            }

            float t = native.ConvertIndexUnit(splineDist, PathIndexUnit.Distance, PathIndexUnit.Normalized);

            Vector3 localPos = native.EvaluatePosition(t);
            Vector3 worldPos = rail.transform.TransformPoint(localPos);

            Vector3 splineTangent = Vector3.Normalize(native.EvaluateTangent(t));
            Vector3 splineUp = native.EvaluateUpVector(t);
            Vector3 worldForward = rail.transform.TransformDirection(splineTangent * headDirectionSign);
            Vector3 worldUp = rail.transform.TransformDirection(splineUp);

            var axisRemapRotation = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(0, 0, 1), new Vector3(0, 1, 0)));
            Quaternion baseWorldRot = Quaternion.LookRotation(worldForward, worldUp) * axisRemapRotation;

            pathHistory.Add(new PathPoint
            {
                position = worldPos,
                rotation = baseWorldRot,
                distanceAtPoint = IsInvertRotation() ? -d : d
            });
        }

        // 1. Выставляем на старте САМ ГОЛОВНОЙ ВАГОН по его передней и задней тележкам
        // В точке 0 истории находится передняя тележка головы, значит её центр смещен назад на headFrontBogieOffset
        float headFrontBogieOffset = GetFrontBogieForwardOffset(this);
        SplineUtility.GetNearestPoint(native, GetHeadWheelsCheckInvert().transform.position, out float3 headWheelsSplinePosition, out float tt);
        _latestLivePoint = new PathPoint
        {
            position = headWheelsSplinePosition,
            rotation = GetHeadWheelsCheckInvert().transform.rotation,
            distanceAtPoint = totalDrivenDistance
        };

        CalculateVagonTransformByBogies(this, -headFrontBogieOffset, out Vector3 headCenterPos, out Quaternion headCenterRot, out Quaternion frontBogieRot, out Quaternion rearBogieRot);
        transform.position = headCenterPos;
        transform.rotation = headCenterRot;
        if (rb != null)
        {
            rb.position = headCenterPos;
            rb.rotation = headCenterRot;
        }
        ApplyBogiesRotation(this, frontBogieRot, rearBogieRot);

        // 2. Выставляем все ведомые вагоны
        float accumulatedOffset = 0f;
        foreach (TrainModel vagon in chainedVagons)
        {
            if (vagon == this) continue;

            accumulatedOffset += vagonSpacing;
            // Вычитаем headFrontBogieOffset, так как отсчет истории (0) начинается от передней тележки головы, а не от центра головы
            float targetCenterHistoryDist = -(accumulatedOffset + headFrontBogieOffset);

            CalculateVagonTransformByBogies(vagon, targetCenterHistoryDist, out Vector3 vagonCenterPos, out Quaternion finalVagonRot, out Quaternion frontBogieRot1, out Quaternion rearBogieRot1);

            vagon.transform.position = vagonCenterPos;
            vagon.transform.rotation = finalVagonRot;

            var vagonRb = vagon.GetComponent<Rigidbody>();
            if (vagonRb != null)
            {
                vagonRb.position = vagonCenterPos;
                vagonRb.rotation = finalVagonRot;
            }
            ApplyBogiesRotation(vagon, frontBogieRot1, rearBogieRot1);
        }

        // возвращаем позиции всех сущностей в entity attachment zone и включаем ее
        eaz.RestoreEntityPositions();
        eaz.SetActive(true);
        
        initialized = true;
    }

    public float GetMaxPossibleSpeed()
    {
        float maxAllowedSpeed = 25f; // из-за тупиков
        if (isDeadEnd)
        {
            float remainingDistance = 0f;
            if (beginIsDeadEnd) remainingDistance = currentSplineDistance - deadEndPosition;
            else if (endIsDeadEnd) remainingDistance = deadEndPosition - currentSplineDistance;

            remainingDistance = Mathf.Clamp(remainingDistance, 0f, remainingDistance);
            // Debug.Log($"remaining distance = {remainingDistance} m");

            float deadEndAllowedSpeed = Mathf.Sqrt(2 * brakingDeceleration * remainingDistance);
            maxAllowedSpeed = Mathf.Min(maxAllowedSpeed, deadEndAllowedSpeed);
        }

        return maxAllowedSpeed;
    }

    private void FixedUpdate()
    {
        if (!active || !initialized) return;

        // 1. Физика активной головы
        float maxPossibleSpeed = GetMaxPossibleSpeed();

        float newSpeedMagnitude = Mathf.Clamp(Mathf.Abs(currentSpeedMagnitude) - frictionDeceleration * Time.fixedDeltaTime, 0f, maxPossibleSpeed);
        float speedSign = Mathf.Sign(currentSpeedMagnitude);
        currentSpeedMagnitude = newSpeedMagnitude * speedSign;

        if (currentSpeedMagnitude > railBlockAllowedSpeed)
        {
            SetBraking(true);
        }

        if (IsBraked() && Mathf.Abs(currentSpeedMagnitude) > 0f)
        {
            float brakeDecel = brakingDeceleration * GetBrakeStrength() * Time.fixedDeltaTime;
            float speedAfterBraking = Mathf.Clamp(Mathf.Abs(currentSpeedMagnitude) - brakeDecel, 0f, maxPossibleSpeed);
            currentSpeedMagnitude = speedAfterBraking * speedSign;
        }

        currentSpeed = transform.forward * currentSpeedMagnitude;

        float headDirectionSign = GetSplineDirectionSign();
        float driveDirectionModifier = IsInvertRotation() ? -1f : 1f;

        float deltaDistance = currentSpeedMagnitude * Time.fixedDeltaTime * headDirectionSign * driveDirectionModifier;
        currentSplineDistance += deltaDistance;

        // 2. Расчет позиции ПЕРЕДНЕЙ ТЕЛЕЖКИ головного вагона на сплайне
        var native = new NativeSpline(currentSpline);
        float t = native.ConvertIndexUnit(currentSplineDistance, PathIndexUnit.Distance, PathIndexUnit.Normalized);

        Vector3 localBogiePosition = native.EvaluatePosition(t);
        Vector3 worldHeadBogiePosition = rail.transform.TransformPoint(localBogiePosition);

        Vector3 splineTangent = Vector3.Normalize(native.EvaluateTangent(t));
        Vector3 splineUp = native.EvaluateUpVector(t);
        Vector3 worldForward = rail.transform.TransformDirection(splineTangent * headDirectionSign);
        Vector3 worldUp = rail.transform.TransformDirection(splineUp);

        var axisRemapRotation = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(0, 0, 1), new Vector3(0, 1, 0)));
        Quaternion baseWorldRotation = Quaternion.LookRotation(worldForward, worldUp) * axisRemapRotation;

        // 3. Запись истории движения передней тележки головного вагона
        totalDrivenDistance += Mathf.Abs(deltaDistance);

        _latestLivePoint = new PathPoint
        {
            position = worldHeadBogiePosition,
            rotation = baseWorldRotation,
            distanceAtPoint = totalDrivenDistance
        };

        RecordCustomPosition(worldHeadBogiePosition, baseWorldRotation, totalDrivenDistance, forceRecord: false);

        // 4. Вычисляем позицию и поворот центра ГОЛОВНОГО вагона по его передней и задней тележкам
        float headFrontBogieOffset = GetFrontBogieForwardOffset(this);
        float headCenterHistoryDist = totalDrivenDistance - headFrontBogieOffset;

        CalculateVagonTransformByBogies(this, headCenterHistoryDist, out Vector3 headCenterPos, out Quaternion finalHeadRotation, out Quaternion frontBogieRot, out Quaternion rearBogieRot);

        rb.MovePosition(headCenterPos);
        rb.MoveRotation(finalHeadRotation);
        ApplyBogiesRotation(this, frontBogieRot, rearBogieRot);

        // 5. Позиционирование ведомых вагонов по тележкам через историю
        float accumulatedOffset = 0f;
        foreach (TrainModel vagon in chainedVagons)
        {
            if (vagon == this) continue;

            accumulatedOffset += vagonSpacing;
            float targetCenterHistoryDist = totalDrivenDistance - headFrontBogieOffset - accumulatedOffset;

            CalculateVagonTransformByBogies(vagon, targetCenterHistoryDist, out Vector3 vagonCenterPos, out Quaternion finalVagonRot, out Quaternion frontBogieRot1, out Quaternion rearBogieRot1);
            vagon.MoveVagonExplicitly(vagonCenterPos, finalVagonRot);
            ApplyBogiesRotation(vagon, frontBogieRot1, rearBogieRot1);
        }

        CleanUpHistory(accumulatedOffset + headFrontBogieOffset + 15f);
    }

    /// <summary>
    /// Вычисляет позицию и вращение центра вагона на основе положений его передней и задней тележек.
    /// </summary>
    private void CalculateVagonTransformByBogies(TrainModel vagon, float targetCenterHistoryDistance, out Vector3 centerPosition,
        out Quaternion centerRotation,
        out Quaternion headBogieRotation,
        out Quaternion tailBogieRotation)
    {
        Transform headWheels = vagon.GetHeadWheelsCheckInvert().transform;
        Transform tailWheels = vagon.GetTailWheelsCheckInvert().transform;

        if (headWheels == null || tailWheels == null)
        {
            PathPoint fallbackPoint = GetPointFromHistory(targetCenterHistoryDistance);
            centerPosition = fallbackPoint.position;
            centerRotation = CalculateVagonRotation(vagon, fallbackPoint.rotation);
            headBogieRotation = centerRotation;
            tailBogieRotation = centerRotation;
            return;
        }

        // Вычисляем продольные смещения тележек в локальных координатах вагона (без влияния высоты Y)
        Vector3 localHeadWheels = vagon.transform.InverseTransformPoint(headWheels.position);
        Vector3 localTailWheels = vagon.transform.InverseTransformPoint(tailWheels.position);

        float frontBogieOffsetFromCenter = Mathf.Abs(localHeadWheels.z);
        // Точная жесткая база между шкворнями тележек по прямой
        float wheelbase = Vector3.Distance(headWheels.position, tailWheels.position);

        // Точка передней тележки в истории (для головного вагона это будет ровно totalDrivenDistance)
        float headBogieHistoryDist = targetCenterHistoryDistance + frontBogieOffsetFromCenter;
        PathPoint headBogiePoint = GetPointFromHistory(headBogieHistoryDist);
        // Бинарный поиск задней тележки в истории на расстоянии wheelbase по прямой
        PathPoint tailBogiePoint = FindPointAtDirectDistanceInHistory(headBogiePoint.position, headBogieHistoryDist, wheelbase);

        // Вычисляем вращения для обеих тележек по их точкам в истории
        headBogieRotation = CalculateVagonRotation(vagon, headBogiePoint.rotation);
        tailBogieRotation = CalculateVagonRotation(vagon, tailBogiePoint.rotation);

        // Центр вагона между тележками
        float centerRatio = (wheelbase > 0.001f) ? (frontBogieOffsetFromCenter / wheelbase) : 0.5f;
        centerPosition = Vector3.Lerp(headBogiePoint.position, tailBogiePoint.position, Mathf.Clamp01(centerRatio));

        // Направление кузова вагона от задней тележки к передней
        Vector3 bogieForward = (headBogiePoint.position - tailBogiePoint.position).normalized;
        Vector3 headUp = headBogiePoint.rotation * Vector3.up;
        Vector3 tailUp = tailBogiePoint.rotation * Vector3.up;
        Vector3 averageUp = (headUp + tailUp).normalized;
        if (averageUp == Vector3.zero) averageUp = Vector3.up;
        Quaternion baseBogieRotation;
        if (bogieForward != Vector3.zero)
        {
            var axisRemapRotation = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(0, 0, 1), new Vector3(0, 1, 0)));
            baseBogieRotation = Quaternion.LookRotation(bogieForward, averageUp) * axisRemapRotation;
        }
        else
        {
            baseBogieRotation = headBogiePoint.rotation;
        }
        centerRotation = CalculateVagonRotation(vagon, baseBogieRotation);
        // Debug.Log($"vagon {vagon.gameObject.name}: position = {centerPosition}, rotation = {centerRotation}, " +
        // $"headBogiePoint = {headBogiePoint.position}, rearBogiePoint = {tailBogiePoint.position}");
    }

    /// 
    /// Применяет мировое вращение к передней и задней тележкам вагона.
    /// 
    private void ApplyBogiesRotation(TrainModel vagon, Quaternion headBogieRot, Quaternion tailBogieRot)
    {
        Transform headWheels = vagon.GetHeadWheelsCheckInvert().transform;
        Transform tailWheels = vagon.GetTailWheelsCheckInvert().transform;
        if (headWheels != null)
        {
            headWheels.rotation = headBogieRot;
        }
        if (tailWheels != null)
        {
            tailWheels.rotation = tailBogieRot;
        }
    }

    /// 
    /// Бинарный поиск точки в истории позади startHistoryDist, находящейся на точном расстоянии directDistance по прямой от startWorldPos.
    /// 
    private PathPoint FindPointAtDirectDistanceInHistory(Vector3 startWorldPos, float startHistoryDist, float directDistance)
    {
        float minArc = 0f;
        float maxArc = directDistance * 2.0f;
        PathPoint bestPoint = GetPointFromHistory(startHistoryDist - directDistance);
        for (int i = 0; i < 16; i++)
        {
            float midArc = (minArc + maxArc) * 0.5f;
            float candidateHistoryDist = startHistoryDist - midArc;
            PathPoint candidatePoint = GetPointFromHistory(candidateHistoryDist);
            float currentDirectDist = Vector3.Distance(startWorldPos, candidatePoint.position);
            if (currentDirectDist < directDistance)
            {
                minArc = midArc;
            }
            else
            {
                maxArc = midArc;
            }
            bestPoint = candidatePoint;
        }
        return bestPoint;
    }


    // Вспомогательный метод расчета вращения (остается из прошлого ответа)
    private Quaternion CalculateVagonRotation(TrainModel vagon, Quaternion baseSplineRotation)
    {
        float headDirectionSign = GetSplineDirectionSign();
        float vagonDirectionSign = vagon.GetSplineDirectionSign();
        if (headDirectionSign != vagonDirectionSign)
        {
            baseSplineRotation *= Quaternion.Euler(0, 180, 0);
        }
        if (vagon.IsInvertRotation())
        {
            baseSplineRotation *= Quaternion.Euler(0, 180, 0);
        }
        return baseSplineRotation;
    }

    private void RecordCustomPosition(Vector3 position, Quaternion baseRotation, float absoluteDistance, bool forceRecord)
    {
        if (forceRecord || pathHistory.Count == 0)
        {
            pathHistory.Add(new PathPoint { position = position, rotation = baseRotation, distanceAtPoint = absoluteDistance });
            return;
        }
        PathPoint lastPoint = pathHistory[pathHistory.Count - 1];
        float distanceSinceLastRecord = Mathf.Abs(absoluteDistance - lastPoint.distanceAtPoint);
        float angleSinceLastRecord = Quaternion.Angle(baseRotation, lastPoint.rotation);
        if (distanceSinceLastRecord >= recordingDistanceStep || angleSinceLastRecord >= recordingAngleStep)
        {
            pathHistory.Add(new PathPoint
            {
                position = position,
                rotation = baseRotation,
                distanceAtPoint = absoluteDistance
            });
        }
    }

    // Метод GetPointFromHistory остается прежним (бинарный поиск с Lerp/Slerp)
    private PathPoint GetPointFromHistory(float targetDistance)
    {
        if (pathHistory.Count == 0)
            return _latestLivePoint.distanceAtPoint > 0f ? _latestLivePoint : new PathPoint { position = rb.position, rotation = rb.rotation };

        // Если запрос ушел в прошлое дальше самой старой точки
        if (targetDistance <= pathHistory[0].distanceAtPoint)
            return pathHistory[0];

        PathPoint lastRecorded = pathHistory[pathHistory.Count - 1];

        // ИСПРАВЛЕНИЕ РЫВКОВ: Если цель находится между последней записанной точкой и текущим кадром (_latestLivePoint)
        if (targetDistance >= lastRecorded.distanceAtPoint)
        {
            if (targetDistance >= _latestLivePoint.distanceAtPoint)
                return _latestLivePoint;

            float liveDiff = _latestLivePoint.distanceAtPoint - lastRecorded.distanceAtPoint;
            float liveT = (liveDiff > 0.00001f) ? (targetDistance - lastRecorded.distanceAtPoint) / liveDiff : 1f;

            return new PathPoint
            {
                position = Vector3.Lerp(lastRecorded.position, _latestLivePoint.position, liveT),
                rotation = Quaternion.Slerp(lastRecorded.rotation, _latestLivePoint.rotation, liveT),
                distanceAtPoint = targetDistance
            };
        }

        // Стандартный бинарный поиск по записанной истории
        int low = 0;
        int high = pathHistory.Count - 1;
        while (low <= high)
        {
            int mid = (low + high) / 2;
            if (pathHistory[mid].distanceAtPoint < targetDistance) low = mid + 1;
            else high = mid - 1;
        }

        PathPoint p0 = pathHistory[Mathf.Max(0, low - 1)];
        PathPoint p1 = pathHistory[Mathf.Min(pathHistory.Count - 1, low)];

        float diff = p1.distanceAtPoint - p0.distanceAtPoint;
        float t = (diff > 0.00001f) ? (targetDistance - p0.distanceAtPoint) / diff : 0f;

        return new PathPoint
        {
            position = Vector3.Lerp(p0.position, p1.position, t),
            rotation = Quaternion.Slerp(p0.rotation, p1.rotation, t),
            distanceAtPoint = targetDistance
        };
    }


    private void CleanUpHistory(float maxRequiredOffset)
    {
        float minRequiredDistance = totalDrivenDistance - maxRequiredOffset;
        while (pathHistory.Count > 2 && pathHistory[0].distanceAtPoint < minRequiredDistance)
        {
            pathHistory.RemoveAt(0);
        }
    }

    private void ResetHistory()
    {
        pathHistory.RemoveAll((x) => true);
    }

    public bool IsActive() => active;
    public void SetActive(bool active)
    {
        this.active = active;
        engine.SetActive(active);
        UpdateLights();
        controlPanelController.UpdateState(active);
        if (this.active)
            InitializeVagons();
    }

    public void SetLightsEnabled(bool lightsEnabled)
    {
        this.lightsEnabled = lightsEnabled;
        UpdateLights();
    }

    public void SetCabinLightEnabled(bool enabled)
    {
        cabinLightEnabled = enabled;
    }

    public void UpdateLights()
    {
        bool lightCondition = active && lightsEnabled;
        bool upperLightCondition = IsPoweredUp() && !active;
        foreach (LightRenderController light in headLights)
        {
            light.SetShouldBeEnabled(lightCondition);
        }
        foreach (LightEmissivePartController hlc in headLightControllers)
        {
            if (lightCondition) hlc.Activate(); else hlc.Deactivate();
        }
        foreach (LightEmissivePartController hlc in upperHeadLightControllers)
        {
            if (upperLightCondition) hlc.Activate(); else hlc.Deactivate();
        }
    }

    override protected void UpdateState()
    {
        base.UpdateState();
        speedController.SetSpeedText(GetCurrentSpeed());

        bool cabinLightEnabled = IsPoweredUp() && this.cabinLightEnabled;
        if (cabinLightEnabled != cabinLight.IsActive()) cabinLight.SetState(cabinLightEnabled);
    }
}
