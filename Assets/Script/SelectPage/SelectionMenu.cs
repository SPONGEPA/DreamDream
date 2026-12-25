using System;
using System.Collections.Generic;
using Script.PageState;
using UnityEngine;

namespace Script.SelectPage
{
    internal sealed class SelectionMenu
    {
        private readonly MenuPage page;
        private readonly SelectionView view;
        private readonly ChoiceRow[] rows;
        private readonly Action save, cancel;
        private readonly bool compactOnly;
        private readonly int opened;
        private int active;
        private bool closing;
        private ChoiceRow Row => rows[active];
        private bool CanConfirm => Array.TrueForAll(rows, row => row.Current != null);

        internal static SelectionMenu Solo(SceneStateController controller, Dictionary<string, string> info, params Choice[] kinds)
        {
            var page = MenuPage.Scene();
            var choices = Array.ConvertAll(kinds, k => new ChoiceRow(k, info));
            bool map = kinds.Length == 1 && kinds[0] == Choice.Map;
            var difficulty = Npc.SoloDuel.ReadDifficulty(info);
            void Return() => controller.SetState(new SelectState(controller, info), "SelectState");
            void Apply()
            {
                foreach (var row in choices) row.Apply(info);
                if (map) info[Npc.SoloDuel.DifficultyKey] = difficulty.ToString();
                Return();
            }
            var menu = new SelectionMenu(page, choices, Apply, Return);
            if (map)
            {
                var buttons = menu.view.DifficultyButtons;
                void Choose(Map.MapDifficulty value)
                {
                    difficulty = value;
                    for (int i = 0; i < buttons.Length; i++) buttons[i].interactable = i != (int)value;
                }
                for (int i = 0; i < buttons.Length; i++)
                {
                    var value = (Map.MapDifficulty)i;
                    page.Bind(buttons[i], () => Choose(value));
                }
                Choose(difficulty);
            }
            return menu;
        }

        internal SelectionMenu(MenuPage page, ChoiceRow[] choices, Action save, Action cancel, string seat = null)
        {
            this.page = page;
            rows = choices;
            this.save = save;
            this.cancel = cancel;
            opened = Time.frameCount;
            view = page.GetComponent<SelectionView>();
            if (view == null) throw new InvalidOperationException("选择页缺少 SelectionView");
            if (view.Seat != null) view.Seat.text = seat;
            page.Bind(view.Back, () => Exit(false));
            page.Bind(view.Confirm, () => Exit(true));

            // Never bind a changed catalogue to the old artwork by position.
            compactOnly = !view.Normal.Matches(rows);
            if (!compactOnly) view.Normal.Bind(page, Pick, Step);
            view.Compact.Bind(page, Pick, Step);
            page.SizeChanged += Refresh;
            Refresh(page.Compact);
        }

        private void Exit(bool apply)
        {
            if (closing || apply && !CanConfirm) return;
            closing = true;
            page.SizeChanged -= Refresh;
            page.Seal();
            if (apply) save(); else cancel();
        }

        internal void Tick()
        {
            if (closing || opened == Time.frameCount) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Exit(false); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) { Exit(true); return; }
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Step(-1);
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Step(1);
            else if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.Tab) ||
                Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                if (rows.Length > 1) Pick((active + 1) % rows.Length);
                else if (Row.Kind == Choice.Map) Step(2);
            }
        }

        private void Step(int delta)
        {
            int n = Row.Items.Count;
            if (n > 1) Pick(active, (Row.Index + n + delta) % n);
        }

        private void Pick(int row, int index = -1)
        {
            if (closing || row == active && (index < 0 || index == Row.Index)) return;
            active = row;
            if (index >= 0) Row.Index = index;
            Refresh(page.Compact);
        }

        private void Refresh(bool compact) => view.Show(rows, active, compact || compactOnly, CanConfirm);
    }
}
