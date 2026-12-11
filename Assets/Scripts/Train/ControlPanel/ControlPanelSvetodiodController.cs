using UnityEngine;

public class ControlPanelSvetodiodController : MonoBehaviour
{
    [SerializeField] Color color;
    [SerializeField] float intensity = 1f;
    [SerializeField] float blinkPeriod = 0.5f;
    Material material;
    [SerializeField] bool active = false;
    [SerializeField] bool blink = false;
    bool currentBlinkState = true;
    float timer = 0f;

    private void Awake()
    {
        material = GetComponent<Renderer>().material;
    }

    private void Start() {
        ChangeState(false, false);
    }

    public void ChangeStateNoBlink(bool state)
    {
        ChangeState(state, false);
    }
    public void ChangeStateBlink(bool state)
    {
        ChangeState(state, true);
    }

    public void ChangeState(bool state, bool blink = false)
    {
        active = state;
        this.blink = blink;
        currentBlinkState = true;
        timer = 0f;
        UpdateLights();
    }

    void UpdateLights()
    {
        material.SetColor("_EmissionColor", (active && currentBlinkState) ? color * intensity : Color.black);
        timer = 0f;
    }

    private void Update()
    {
        if (active && blink)
        {
            timer += Time.deltaTime;
            if (timer > blinkPeriod)
            {
                currentBlinkState = !currentBlinkState;
                timer = 0f;
            }
        }
        else
        {
            timer = 0f;
            currentBlinkState = true;
        }
    }
}
