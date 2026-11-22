using UnityEngine;

public class ControlPanelController : MonoBehaviour
{
    [SerializeField] HeadTrainModel linkedModel;
    [SerializeField] ControlPanelElementController doorsLeft, doorsRight;
    [SerializeField] ControlPanelSvetodiodController doorsLeft_s, doorsRight_s, speedOch_s, speed0_s, speed40_s, speed60_s, speed70_s, speed80_s;
    [SerializeField] SpeedController speedController;

    public void UpdateState(bool newState)
    {
        if (newState)
        {
            bool leftDoorsOpened = linkedModel.LeftDoorsOpened();
            bool rightDoorsOpened = linkedModel.RightDoorsOpened();

            doorsLeft.SetState(leftDoorsOpened);
            doorsRight.SetState(rightDoorsOpened);

            doorsLeft_s.ChangeState(leftDoorsOpened, false);
            doorsRight_s.ChangeState(rightDoorsOpened, false);
        }
        speedController.gameObject.SetActive(newState);
    }

    public void UpdateSpeedSvetodiods(bool och, float currentAllowedSpeed, bool? nextOch = null, float? nextAllowedSpeed = null)
    {
        bool[] mask = new bool[6], nextMask = new bool[6];
        mask[0] = och;
        if (!mask[0])
        {
            if (Mathf.Approximately(currentAllowedSpeed, 0f))
            {
                mask[1] = true;
            }
            else if (Mathf.Approximately(currentAllowedSpeed, 40f / 3.6f))
            {
                mask[2] = true;
            }
            else if (Mathf.Approximately(currentAllowedSpeed, 60f / 3.6f))
            {
                mask[3] = true;
            }
            else if (Mathf.Approximately(currentAllowedSpeed, 70f / 3.6f))
            {
                mask[4] = true;
            }
            else if (Mathf.Approximately(currentAllowedSpeed, 80f / 3.6f))
            {
                mask[5] = true;
            }
        }

        if (nextOch != null)
        {
            nextMask[0] = (bool)nextOch;
            if (!nextMask[0])
            {
                if (Mathf.Approximately((float)nextAllowedSpeed, 0f))
                {
                    nextMask[1] = true;
                }
                else if (Mathf.Approximately((float)nextAllowedSpeed, 40f / 3.6f))
                {
                    nextMask[2] = true;
                }
                else if (Mathf.Approximately((float)nextAllowedSpeed, 60f / 3.6f))
                {
                    nextMask[3] = true;
                }
                else if (Mathf.Approximately((float)nextAllowedSpeed, 70f / 3.6f))
                {
                    nextMask[4] = true;
                }
                else if (Mathf.Approximately((float)nextAllowedSpeed, 80f / 3.6f))
                {
                    nextMask[5] = true;
                }
            }
        }

        string debugString1 = "", debugString2 = "";
        for (int i = 0; i < 6; i++)
        {
            debugString1 += mask[i] ? '1' : '0';
            debugString2 += nextMask[i] ? '1' : '0';
        }
        Debug.Log($"Switching lights - enabled: {debugString1}, blink: {debugString2} (och = {och}, nextOch = {nextOch}, speed = {currentAllowedSpeed}, nextSpeed = {nextAllowedSpeed})");

        speedOch_s.ChangeState(mask[0] || nextMask[0], nextMask[0] && !mask[0]);
        speed0_s.ChangeState(mask[1] || nextMask[1], nextMask[1] && !mask[1]);
        speed40_s.ChangeState(mask[2] || nextMask[2], nextMask[2] && !mask[2]);
        speed60_s.ChangeState(mask[3] || nextMask[3], nextMask[3] && !mask[3]);
        speed70_s.ChangeState(mask[4] || nextMask[4], nextMask[4] && !mask[4]);
        speed80_s.ChangeState(mask[5] || nextMask[5], nextMask[5] && !mask[5]);
    }
}
