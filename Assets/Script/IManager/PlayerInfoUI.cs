using System.Collections;
using Script.Charactor;
using UnityEngine;
using UnityEngine.UI;

namespace Script.IManager
{
    public class PlayerInfoUI:IUserInterface
    {
        private GameObject Current_HP;
        private int playerHP_Max;
        private int playerHP_Current;

        private GameObject Current_San;
        private float san_Max;
        private float san_Current;
        
        private GameObject mapIntroduceUI;//地图介绍
        private GameObject mapNameUI;//地图介绍
        private GameObject missionIntroduceUI;//任务介绍
        private GameObject taskProgressUI;//任务进度

        private float timeCounter = 0;

        private Image hpFillImage;//血条填充图，用于受击闪红
        private Color hpFillOriginColor = Color.white;
        private float hpFlashTimer = 0;
        private const float HpFlashDuration = 0.2f;
        private static readonly Color HpFlashColor = new Color(1f, 0.25f, 0.25f, 1f);

        private float TimeCounter
        {
            get { return timeCounter; }
            set
            {
                timeCounter = value;
                if (timeCounter > 3)
                {
                    CloseMapNameUIAndMapIntroduceUI();
                }
            }
        }

        public PlayerInfoUI(DreamDreamGame DDGame) : base(DDGame)
        {
        }

        public void PlayerInfoUIBegin()
        {
            playerHP_Max = DreamDreamGame.Instance.GetHP();
            playerHP_Current = playerHP_Max;
            san_Max = DreamDreamGame.Instance.GetSan();
            san_Current = DreamDreamGame.Instance.GetSan();
            Current_HP = GameObject.Find("CurrentHP");
            Current_San = GameObject.Find("CurrentSan");
            CacheHpFillImage();
            SetHP_UI(playerHP_Current);
            
            mapIntroduceUI = GameObject.Find("mapIntroduceUI");
            mapNameUI = GameObject.Find("mapNameUI");
            missionIntroduceUI = GameObject.Find("missionIntroduceUI");
            taskProgressUI = GameObject.Find("taskProgressUI");
            
            SetMapNameUI();
            ICharacter local = DreamDreamGame.Instance.LocalCharacter;
            if (local != null) SetMissionIntroduceUI(local);
            SetMapIntroduceUI();
        }

        public override void Update()
        {
            TimeCounter += Time.deltaTime;
            UpdateHpFlash();
        }

        public override void Release()
        {
            RestoreHpFillColor();
            hpFillImage = null;
            Current_HP = null;
            Current_San = null;
            
            mapIntroduceUI = null;
            mapNameUI = null;
            missionIntroduceUI = null;
            taskProgressUI = null;
        }

        public void SetHP_UI(int newHP)
        {
            // 掉血时让血条闪一下，给玩家一个明确的受击反馈。
            if (newHP < playerHP_Current) StartHpFlash();

            playerHP_Current = newHP;
            if (Current_HP == null || playerHP_Max <= 0)
            {
                return;
            }

            Slider slider = Current_HP.GetComponent<Slider>();
            if (slider != null)
            {
                slider.value = (float)playerHP_Current / playerHP_Max;
            }
        }

        private void CacheHpFillImage()
        {
            hpFillImage = null;
            if (Current_HP == null) return;

            Slider slider = Current_HP.GetComponent<Slider>();
            if (slider == null || slider.fillRect == null) return;

            hpFillImage = slider.fillRect.GetComponent<Image>();
            if (hpFillImage != null) hpFillOriginColor = hpFillImage.color;
        }

        private void StartHpFlash()
        {
            if (hpFillImage == null) return;

            hpFlashTimer = HpFlashDuration;
            hpFillImage.color = HpFlashColor;
        }

        private void UpdateHpFlash()
        {
            if (hpFlashTimer <= 0) return;

            hpFlashTimer -= Time.deltaTime;
            if (hpFlashTimer <= 0) RestoreHpFillColor();
        }

        private void RestoreHpFillColor()
        {
            hpFlashTimer = 0;
            if (hpFillImage != null) hpFillImage.color = hpFillOriginColor;
        }
        
        public void SetSan_UI(float newSan)
        {
            san_Current = newSan;
            if (Current_San == null || san_Max <= 0)
            {
                return;
            }

            Slider slider = Current_San.GetComponent<Slider>();
            if (slider != null)
            {
                slider.value = san_Current / san_Max;
            }
        }

        public void SetTaskProgressUI()
        {
            if (taskProgressUI != null)
            {
                taskProgressUI.GetComponent<Text>().text = DreamDreamGame.Instance.GetTaskProgress();
            }
        }
        
        public void SetMissionIntroduceUI(ICharacter character)
        {
            if (missionIntroduceUI != null)
            {
                missionIntroduceUI.GetComponent<Text>().text = DreamDreamGame.Instance.GetMission(character);
            }
        }
        
        public void SetMapNameUI()
        {
            if (mapNameUI!=null)
            {
                mapNameUI.GetComponent<Text>().text = DreamDreamGame.Instance.GetMapName();
            }
        }
        
        public void SetMapIntroduceUI()
        {
            if (mapIntroduceUI!=null)
            {
                mapIntroduceUI.GetComponent<Text>().text = DreamDreamGame.Instance.GetMapIntroduce();
            }
        }

        public void CloseMapNameUIAndMapIntroduceUI()
        {
            //mapNameUI.SetActive(false);
            //mapIntroduceUI.SetActive(false);
        }
    }
}