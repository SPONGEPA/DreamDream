using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Script.SelectPage
{
    public sealed class ResultView : MonoBehaviour
    {
        [System.Serializable]
        internal sealed class StatRow
        {
            [SerializeField] internal RectTransform Root;
            [SerializeField] internal ResultStat[] Cards;
        }

        private enum Outcome { Neutral, Win, Loss, Draw }

        [SerializeField] internal Text Mode, Title, Map, Loadout;
        [SerializeField] internal Image Star;
        [SerializeField] internal StatRow[] Rows;
        [SerializeField] internal RectTransform SoloActions, RoomActions;
        [SerializeField] internal Button SoloReturn, Replay, RoomReturn, ReturnOnly;
        [SerializeField] internal Text HostHint, GuestHint;
        [SerializeField] private Image ribbon;
        [SerializeField] private Sprite winRibbon, lossRibbon, drawRibbon, neutralRibbon;
        [SerializeField] private Sprite winStar, lossStar, drawStar, neutralStar;
        [SerializeField] private ResultConfetti confetti;

        private readonly List<Counter> counters = new List<Counter>(3);
        private Outcome outcome;
        private Vector3 starScale;
        private Quaternion starRotation;
        private float started;
        private bool playing;

        private static Outcome Classify(bool draw, int winner, int team)
        {
            if (draw) return Outcome.Draw;
            if (winner == 0) return Outcome.Loss;
            if ((team != 1 && team != 2) || (winner != 1 && winner != 2)) return Outcome.Neutral;
            return team == winner ? Outcome.Win : Outcome.Loss;
        }

        internal void Present(bool draw, int winner, int team)
        {
            outcome = Classify(draw, winner, team);
            bool neutral = outcome == Outcome.Neutral;
            ribbon.type = neutral ? Image.Type.Sliced : Image.Type.Simple;
            ribbon.sprite = outcome switch
            {
                Outcome.Win => winRibbon,
                Outcome.Loss => lossRibbon,
                Outcome.Draw => drawRibbon,
                _ => neutralRibbon
            };
            Star.sprite = outcome switch
            {
                Outcome.Win => winStar,
                Outcome.Loss => lossStar,
                Outcome.Draw => drawStar,
                _ => neutralStar
            };
            Star.color = neutral ? Title.color : Color.white;
            if (!Title.TryGetComponent<Shadow>(out var depth)) depth = Title.gameObject.AddComponent<Shadow>();
            depth.effectDistance = new Vector2(0, -4);
            depth.effectColor = Color.Lerp(Title.color, MenuPage.Ink, .58f);
            Title.color = Color.Lerp(Title.color, MenuPage.White, .25f);
            if (!playing)
            {
                starScale = Star.rectTransform.localScale;
                starRotation = Star.rectTransform.localRotation;
            }
            started = Time.unscaledTime;
            playing = true;
            Update();
        }

        private void Update()
        {
            if (!playing) return;
            float t = Time.unscaledTime - started;
            float tilt = outcome == Outcome.Loss ? 12 : -14;
            float peak = outcome == Outcome.Win ? 1.1f : 1.04f;
            float scale = t < .26f ? Mathf.SmoothStep(.32f, peak, t / .26f) :
                Mathf.SmoothStep(peak, 1, (t - .26f) / .18f);
            Star.rectTransform.localScale = starScale * scale;
            Star.rectTransform.localRotation = starRotation * Quaternion.Euler(0, 0, Mathf.SmoothStep(tilt, 0, t / .36f));
            if (outcome == Outcome.Win) confetti.Sample(t - .16f);
            for (int i = 0; i < counters.Count; i++) counters[i].Sample((t - .16f - .075f * i) / .65f);
            if (t >= (outcome == Outcome.Win ? 1.72f : 1f)) Finish();
        }

        private void OnDisable() => Finish();

        private void Finish()
        {
            if (playing && Star != null)
            {
                Star.rectTransform.localScale = starScale;
                Star.rectTransform.localRotation = starRotation;
            }
            playing = false;
            if (confetti != null) confetti.enabled = false;
            foreach (var counter in counters) counter.Finish();
            counters.Clear();
        }

        private sealed class Counter
        {
            private readonly Text source, overlay;
            private readonly int target;
            private readonly bool decimalSeconds;
            private readonly string suffix;
            private int previous = -1;

            internal Counter(Text value, int number, bool seconds, string unit)
            {
                source = value;
                target = number;
                decimalSeconds = seconds;
                suffix = unit;
                overlay = Instantiate(value, value.transform.parent, false);
                overlay.name = "ResultCount";
                overlay.raycastTarget = false;
                source.enabled = false;
                Sample(0);
            }

            internal void Sample(float progress)
            {
                if (overlay == null) return;
                if (progress >= 1f) { Finish(); return; }
                float u = 1f - Mathf.Clamp01(progress);
                int current = Mathf.FloorToInt(target * (1f - u * u * u));
                if (previous == current) return;
                previous = current;
                overlay.text = (decimalSeconds ? (current / 10f).ToString("0.0") : current.ToString()) + suffix;
            }

            internal void Finish()
            {
                if (source != null) source.enabled = true;
                if (overlay == null) return;
                overlay.enabled = false;
                Destroy(overlay.gameObject);
            }
        }

        private static bool ParseStat(string value, out int number, out bool seconds, out string suffix)
        {
            number = 0;
            seconds = false;
            suffix = "";
            if (string.IsNullOrEmpty(value)) return false;
            int space = value.IndexOf(' ');
            if (space < 0) return int.TryParse(value, NumberStyles.None, CultureInfo.CurrentCulture, out number);
            suffix = value.Substring(space);
            string first = value.Substring(0, space);
            if (suffix == " 秒")
            {
                if (!decimal.TryParse(first, NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var time)
                    || time > int.MaxValue / 10m || time * 10 != decimal.Truncate(time * 10)) return false;
                number = (int)(time * 10);
                seconds = true;
                return true;
            }
            if (suffix != " 只" && !(suffix.StartsWith(" / ", System.StringComparison.Ordinal) &&
                int.TryParse(suffix.Substring(3), NumberStyles.None, CultureInfo.CurrentCulture, out _))) return false;
            return int.TryParse(first, NumberStyles.None, CultureInfo.CurrentCulture, out number);
        }

        internal void ShowStats(IReadOnlyList<KeyValuePair<string, string>> values)
        {
            Finish();
            foreach (var row in Rows)
            {
                bool show = values.Count > 0 && row.Cards.Length == values.Count;
                row.Root.gameObject.SetActive(show);
                if (!show) continue;
                for (int i = 0; i < values.Count; i++)
                {
                    row.Cards[i].Title.text = values[i].Key;
                    var label = row.Cards[i].Value;
                    label.text = values[i].Value;
                    if (ParseStat(label.text, out int number, out bool seconds, out string unit) && number > 0)
                        counters.Add(new Counter(label, number, seconds, unit));
                }
            }
        }

        internal Button ShowActions(bool online, bool guest, bool replay)
        {
            SoloActions.gameObject.SetActive(replay);
            RoomActions.gameObject.SetActive(online);
            ReturnOnly.gameObject.SetActive(!online && !replay);
            HostHint.gameObject.SetActive(!guest);
            GuestHint.gameObject.SetActive(guest);
            return online ? RoomReturn : replay ? SoloReturn : ReturnOnly;
        }
    }
}
