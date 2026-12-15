using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using Phase = SproutPop.SproutPopGame.Phase;

namespace SproutPop
{
    public sealed class GardenHud : MonoBehaviour
    {
        public Font bold, display;
        public Sprite pill;
        static readonly Color Ink = new Color32(15, 43, 53, 250);
        static readonly Color Cream = new Color32(255, 250, 221, 255);
        static readonly Color Lime = new Color32(206, 248, 93, 255);
        static readonly Color[] Tints =
        {
            new Color32(255, 158, 179, 255), new Color32(255, 217, 92, 255), new Color32(112, 226, 255, 255)
        };
        static readonly string[] Orders = { "Tap the pink cat", "Tap the gold bunny", "Tap the blue bear" };
        Canvas canvas;
        RectTransform safe;
        Image header, primary, secondary, tip, toast;
        Text title, label, action, alternate, hint, points, count, time, feedback;
        Rect area, viewport;
        int lastTime = -1, lastScore = -1, lastCount = -1, lastBest = -1;
        string bestText, result;
        Phase previous;
        (Phase, int, int, int, bool, bool, bool, bool, string) rendered;
        bool initialized;

        void Awake()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            safe = new GameObject("Safe area", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(transform, false);
            header = Panel("Scoreboard", true, 68, 540, 108);
            title = Label(header, display, 62, 0, 11, Lime);
            label = Label(header, bold, 19, 0, -31, Cream);
            points = Label(header, bold, 25, -143, 0, Lime, 168);
            count = Label(header, bold, 26, 0, 0, Cream, 152);
            time = Label(header, bold, 26, 148, 0, Cream, 132);
            secondary = Panel("Options", true, 69, 132, 68);
            alternate = Label(secondary, bold, 22, 0, 0, Cream);
            primary = Panel("Play", false, 62, 316, 72);
            action = Label(primary, bold, 30, 0, 0, Ink);
            tip = Panel("Guide", false, 132, 536, 51);
            hint = Label(tip, bold, 21, 0, 0, Cream);
            toast = Panel("Feedback", true, 153, 254, 48);
            feedback = Label(toast, bold, 22, 0, 0, Lime);
            toast.gameObject.SetActive(false);
            primary.color = Lime;
            Layout();
        }

        Image Panel(string name, bool top, float y, float width, float height)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.sprite = pill;
            image.type = Image.Type.Sliced;
            image.color = Ink;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.SetParent(safe, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, top ? 1 : 0);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(0, top ? -y : y);
            return image;
        }

        Text Label(Image parent, Font font, int size, float x, float y, Color color, float width = 0)
        {
            var text = new GameObject("Label", typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(parent.transform, false);
            text.rectTransform.sizeDelta = new Vector2(width > 0 ? width : parent.rectTransform.sizeDelta.x - 14, size * 1.5f);
            text.rectTransform.anchoredPosition = new Vector2(x, y);
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        void Layout()
        {
            viewport = canvas.pixelRect;
            area = Screen.safeArea;
            if (area.width < 1 || area.height < 1 || area.xMax > viewport.width || area.yMax > viewport.height)
                area = viewport;
            canvas.scaleFactor = Mathf.Min(area.width / 640f, area.height / 720f);
            safe.anchorMin = new Vector2(area.xMin / viewport.width, area.yMin / viewport.height);
            safe.anchorMax = new Vector2(area.xMax / viewport.width, area.yMax / viewport.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        public bool PrimaryHit(Vector2 p) => Hit(primary, p);
        public bool SecondaryHit(Vector2 p) => Hit(secondary, p);
        static bool Hit(Image panel, Vector2 point) => panel.gameObject.activeSelf &&
            RectTransformUtility.RectangleContainsScreenPoint(panel.rectTransform, point);

        public void Refresh(SproutPopGame game, bool valid, bool missing, string message)
        {
            if (area != Screen.safeArea || viewport != canvas.pixelRect) Layout();
            Phase state = game.State;
            bool playing = state == Phase.Playing;
            bool scan = state == Phase.Scan;
            var snapshot = (state, Mathf.CeilToInt(game.Seconds), game.Catches, game.Streak, valid,
                missing, game.TrackingLost, ARSession.state == ARSessionState.Unsupported, message);
            if (initialized && rendered == snapshot) return;
            initialized = true;
            rendered = snapshot;
            bool end = state == Phase.Won || state == Phase.TimeUp;
            bool lost = game.TrackingLost;
            if (lastBest != game.Best)
            {
                lastBest = game.Best;
                bestText = "BEST  " + lastBest;
            }
            if (end && previous != state)
                result = game.Catches + " / 12 caught     •     " + game.Score + " pts     •     " + bestText;
            previous = state;
            bool showOption = state != Phase.Placing && (playing || !game.Practice || state != Phase.Ready || game.CanReturnToAR);
            secondary.gameObject.SetActive(showOption);
            secondary.rectTransform.anchoredPosition = new Vector2(228, -65);
            header.rectTransform.sizeDelta = new Vector2(showOption ? 439 : 540, playing ? 68 : 102);
            header.rectTransform.anchoredPosition = new Vector2(showOption ? -79 : 0, -65);
            title.gameObject.SetActive(!playing);
            label.gameObject.SetActive(!playing);
            points.gameObject.SetActive(playing);
            count.gameObject.SetActive(playing);
            time.gameObject.SetActive(playing);
            primary.gameObject.SetActive(!lost && state != Phase.Placing && (!scan || valid));
            primary.color = playing ? Tints[game.Target] : Lime;
            tip.gameObject.SetActive(!playing || game.Streak > 1);
            toast.gameObject.SetActive(message != null);
            if (message != null) feedback.text = message;
            alternate.text = playing ? "Pause" : scan ? "Practice" : game.CanReturnToAR && state == Phase.Ready ? "Use AR" : game.Practice ? "Home" : "Move";
            if (playing)
            {
                int seconds = Mathf.CeilToInt(game.Seconds);
                if (lastTime != seconds)
                {
                    lastTime = seconds;
                    time.text = seconds + " s";
                    time.color = seconds <= 10 ? Tints[0] : Cream;
                }
                if (lastScore != game.Score)
                {
                    lastScore = game.Score;
                    points.text = lastScore + " pts";
                }
                if (lastCount != game.Catches)
                {
                    lastCount = game.Catches;
                    count.text = lastCount + " / 12";
                }
                action.text = Orders[game.Target];
                hint.text = game.Streak == 2 ? "Double points!" : "Triple points!";
                return;
            }
            title.text = lost ? "Tracking lost" : state switch
            {
                Phase.Paused => "Paused",
                Phase.Won => "Garden cleared!",
                Phase.TimeUp => "Time's up!",
                _ => "Sprout Pop"
            };
            label.text = end ? result : game.Practice ? "PRACTICE     •     " + bestText : bestText;
            action.text = scan ? "Place garden" : state == Phase.Paused ? "Resume" : end ? "Play again" : "Start round";
            if (lost) hint.text = missing ? "Tap Move to place a new garden" : "Point back at the table to recover";
            else if (scan)
                hint.text = ARSession.state == ARSessionState.Unsupported ? "AR unavailable. Tap Practice to play." :
                    valid ? "Center the garden on a clear table" : "Move slowly over a well-lit table";
            else if (state == Phase.Placing) hint.text = "Anchoring your garden...";
            else if (state == Phase.Won)
                hint.text = game.Score == 330 ? "Perfect streak! All 12 in a row" : "Catch all 12 in a row for 330 points";
            else if (end) hint.text = "Follow the prompt to catch all 12";
            else hint.text = "Tap 12 matching critters in 45 seconds";
        }
    }
}