using System.Collections;
using Script.Charactor;
using UnityEngine;
using UnityEngine.UI;

namespace Script.IManager
{
    public class PlayerInfoUI:IUserInterface
    {
        private Slider hp, san;
        private BattlePanel panel;
        private int playerHP_Max, playerHP_Current;
        private float san_Max;
        private int lastHpPercent, lastSanPercent;
        
        private GameObject mapIntroduceUI;//地图介绍
        private GameObject mapNameUI;//地图介绍
        private GameObject missionIntroduceUI;//任务介绍
        private GameObject taskProgressUI;//任务进度

        private float timeCounter = 0;

        private Image hpFillImage;//血条填充图，用于受击闪红
        private Color hpFillOriginColor = Color.white;
        private float hpFlashTimer = 0;
        private const float HpFlashDuration = 0.2f;
        private const float TrailDuration = .25f;
        private float trailTime, trailStart;
        private static readonly Color HpFlashColor = new Color32(255, 66, 104, 255);
        private static readonly Color LowHpColor = new Color32(255, 97, 127, 255);
        private bool LowHealth => hp != null && hp.value > 0f && hp.value <= .3f;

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
            var game = DreamDreamGame.Instance;
            var local = game.LocalCharacter;
            BindMeters(GameObject.Find("CurrentHP")?.GetComponent<Slider>(),
                GameObject.Find("CurrentSan")?.GetComponent<Slider>(),
                local != null ? local.GetHP() : 0, game.GetSan());
            if (!game.IsReplica && san_Max > 0f) SetSan_UI(game.GetCurrentSan());
            
            mapIntroduceUI = GameObject.Find("mapIntroduceUI");
            mapNameUI = GameObject.Find("mapNameUI");
            missionIntroduceUI = GameObject.Find("missionIntroduceUI");
            taskProgressUI = GameObject.Find("taskProgressUI");
            
            SetMapNameUI();
            if (local != null) SetMissionIntroduceUI(local);
            SetMapIntroduceUI();
        }

        public override void Update()
        {
            TimeCounter += Time.deltaTime;
            UpdateHealthEffects(Time.deltaTime);
        }

        public override void Release()
        {
            ResetHealthEffects();
            hpFillImage = null;
            panel = null;
            hp = san = null;
            
            mapIntroduceUI = null;
            mapNameUI = null;
            missionIntroduceUI = null;
            taskProgressUI = null;
        }

        internal void BindMeters(Slider health, Slider sanity, int initialHp, float maxSan)
        {
            ResetHealthEffects();
            hp = health;
            san = sanity;
            panel = hp != null ? hp.GetComponentInParent<BattlePanel>() : null;
            hpFillImage = hp != null && hp.fillRect != null ? hp.fillRect.GetComponent<Image>() : null;
            if (hpFillImage != null) hpFillOriginColor = hpFillImage.color;
            playerHP_Current = playerHP_Max = initialHp;
            san_Max = maxSan;
            lastHpPercent = lastSanPercent = -2;
            SetHP_UI(initialHp);
            if (san != null) san.value = 0;
            if (panel != null) ShowPercent(panel.sanPercent, -1, ref lastSanPercent);
        }

        private static void ShowPercent(Text label, float fraction, ref int last)
        {
            if (label == null) return;
            int value = fraction < 0 ? -1 : fraction == 0 ? 0 : fraction >= 1 ? 100 :
                Mathf.Clamp(Mathf.RoundToInt(fraction * 100), 1, 99);
            if (last == value) return;
            last = value;
            label.text = value < 0 ? "—" : value + "%";
        }

        public void SetHP_UI(int newHP)
        {
            if (hp == null) return;
            float previous = hp.value;
            hp.value = playerHP_Max > 0 ? (float)newHP / playerHP_Max : 0f;
            if (newHP <= 0 || newHP > playerHP_Current) ResetHealthEffects();
            else if (hp.value < previous && newHP < playerHP_Current)
            {
                hpFlashTimer = HpFlashDuration;
                if (panel != null && panel.damageTrail != null)
                {
                    trailStart = previous;
                    trailTime = TrailDuration;
                    panel.damageTrail.rectTransform.anchorMax = new Vector2(previous, 1);
                    panel.damageTrail.enabled = true;
                }
            }
            playerHP_Current = newHP;
            RefreshHealthColor();
            if (panel == null) return;
            ShowPercent(panel.hpPercent, playerHP_Max > 0 ? hp.value : -1, ref lastHpPercent);
            if (panel.lowHealth != null) panel.lowHealth.gameObject.SetActive(LowHealth);
        }

        private void RefreshHealthColor()
        {
            if (hpFillImage != null)
                hpFillImage.color = hpFlashTimer > 0 ? HpFlashColor : LowHealth ? LowHpColor : hpFillOriginColor;
        }

        internal void UpdateHealthEffects(float dt)
        {
            if (hp == null) return;
            if (hpFlashTimer > 0)
            {
                hpFlashTimer -= dt;
                if (hpFlashTimer <= 0) RefreshHealthColor();
            }
            if (panel == null) return;
            if (LowHealth && panel.lowHealth != null)
                panel.lowHealth.canvasRenderer.SetAlpha(.86f + .14f * Mathf.Cos(Time.time * 5f));
            if (trailTime <= 0 || panel.damageTrail == null) return;
            trailTime -= dt;
            if (trailTime <= 0) panel.damageTrail.enabled = false;
            else
            {
                float t = trailTime / TrailDuration;
                panel.damageTrail.rectTransform.anchorMax = new Vector2(Mathf.Lerp(hp.value, trailStart, t * t), 1);
            }
        }

        private void ResetHealthEffects()
        {
            hpFlashTimer = trailTime = 0;
            if (hpFillImage != null) hpFillImage.color = hpFillOriginColor;
            if (panel == null) return;
            if (panel.damageTrail != null) panel.damageTrail.enabled = false;
            if (panel.lowHealth != null) panel.lowHealth.gameObject.SetActive(false);
        }

        public void SetSan_UI(float newSan)
        {
            if (san == null) return;
            san.value = san_Max > 0 ? newSan / san_Max : 0f;
            if (panel != null) ShowPercent(panel.sanPercent, san_Max > 0 ? san.value : -1, ref lastSanPercent);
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