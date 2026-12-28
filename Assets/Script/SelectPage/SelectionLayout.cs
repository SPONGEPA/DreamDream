using System;
using UnityEngine;
using UnityEngine.UI;

namespace Script.SelectPage
{
    [DisallowMultipleComponent]
    internal sealed class SelectionLayout : MonoBehaviour
    {
        [Serializable]
        internal sealed class Line
        {
            [SerializeField] internal Choice Kind;
            [SerializeField] internal Button Tab;
            [SerializeField] internal Text Value;
            [SerializeField] internal GameObject Focus, Grid;
            [SerializeField] internal SelectionCard[] Cards = Array.Empty<SelectionCard>();

            private SelectionCard[] characterCards;
            internal SelectionCard[] VisibleCards => characterCards ?? Cards;

            internal bool MatchCharacters(ChoiceRow row)
            {
                var side = row.Demon ? DreamNet.Side.Demon : DreamNet.Side.Angel;
                var mapped = new SelectionCard[row.Items.Count];
                foreach (var card in Cards)
                {
                    if (card == null) return false;
                    if (!DreamNet.SceneRules.CanChooseCharacter(card.ItemId, side)) continue;
                    int index = row.Items.FindIndex(card.Matches);
                    if (index < 0 || mapped[index] != null) return false;
                    mapped[index] = card;
                }
                if (Array.Exists(mapped, card => card == null)) return false;
                characterCards = mapped;
                return true;
            }
        }

        [SerializeField] internal Line[] Lines;
        [SerializeField] internal GameObject Details, Empty;
        [SerializeField] internal MenuPreview Preview;
        [SerializeField] internal Text PreviewName, PreviewInfo, PageNumber;
        [SerializeField] internal Button Previous, Next;

        internal bool Matches(ChoiceRow[] rows)
        {
            if (Lines.Length != rows.Length) return false;
            for (int i = 0; i < rows.Length; i++)
            {
                var cards = Lines[i].Cards;
                var items = rows[i].Items;
                if (Lines[i].Kind != rows[i].Kind || items.Count == 0) return false;
                if (Lines[i].Kind == Choice.Character)
                {
                    if (!Lines[i].MatchCharacters(rows[i])) return false;
                    continue;
                }
                if (cards.Length != items.Count) return false;
                for (int j = 0; j < cards.Length; j++)
                    if (cards[j] == null || !cards[j].Matches(items[j])) return false;
            }
            return true;
        }

        internal void Bind(MenuPage page, Action<int, int> pick, Action<int> step)
        {
            for (int i = 0; i < Lines.Length; i++)
            {
                int row = i;
                var line = Lines[i];
                if (line.Tab != null) page.Bind(line.Tab, () => pick(row, -1));
                var cards = line.VisibleCards;
                if (line.Kind == Choice.Character)
                    foreach (var card in line.Cards)
                        card.gameObject.SetActive(Array.IndexOf(cards, card) >= 0);
                for (int j = 0; j < cards.Length; j++)
                {
                    int index = j;
                    page.Bind(cards[j].Button, () => pick(row, index));
                }
            }
            if (Previous != null) page.Bind(Previous, () => step(-1));
            if (Next != null) page.Bind(Next, () => step(1));
        }

        internal void Show(ChoiceRow[] rows, int active)
        {
            for (int i = 0; i < Lines.Length; i++)
            {
                var line = Lines[i];
                if (line.Focus != null) line.Focus.SetActive(i == active);
                if (line.Grid != null && line.Tab != null) line.Grid.SetActive(i == active);
                if (line.Value != null) line.Value.text = rows[i].Current?.Title ?? "—";
                var cards = line.VisibleCards;
                for (int j = 0; j < cards.Length; j++)
                {
                    var card = cards[j];
                    var option = rows[i].Items[j];
                    if (line.Kind == Choice.Character)
                    {
                        if (card.Artwork != null) card.Artwork.Show(option, rows[i].Demon);
                        if (card.Tag != null) card.Tag.text = rows[i].Demon ? "梦恶魔" : "梦天使";
                    }
                    if (card.Rule != null && (line.Kind == Choice.Map || line.Kind == Choice.Character))
                        card.Rule.text = option.Summary(rows[i].Demon);
                    card.Highlight(j == rows[i].Index, i == active);
                }
            }

            var row = rows[active];
            var item = row.Current;
            Empty.SetActive(item == null);
            Details.SetActive(item != null);
            if (item == null) return;
            Preview.Show(item, row.Demon);
            PreviewName.text = item.Title;
            PreviewInfo.text = item.Summary(row.Demon);
            if (PageNumber == null) return;
            PageNumber.text = $"{row.Label}    /    {row.Index + 1}  /  {row.Items.Count}";
            Previous.gameObject.SetActive(row.Items.Count > 1);
            Next.gameObject.SetActive(row.Items.Count > 1);
        }
    }
}
