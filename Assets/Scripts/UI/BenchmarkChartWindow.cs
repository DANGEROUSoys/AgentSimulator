using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AgentSimulator.UI
{
    using AgentSimulator.AgentCore;
    using AgentSimulator.Environment;

    public class BenchmarkChartWindow : MonoBehaviour
    {
        private const int TextureWidth = 820;
        private const int TextureHeight = 250;
        private const int MovingAverageWindow = 10;

        [SerializeField] private GameObject _modalRoot;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _subtitleText;
        [SerializeField] private RawImage _rewardChartImage;
        [SerializeField] private TMP_Text _yMaxText;
        [SerializeField] private TMP_Text _yMidText;
        [SerializeField] private TMP_Text _yMinText;
        [SerializeField] private TMP_Text _xEndText;
        [SerializeField] private Image _successBarFill;
        [SerializeField] private TMP_Text _successBarValue;
        [SerializeField] private Image _efficiencyBarFill;
        [SerializeField] private TMP_Text _efficiencyBarValue;
        [SerializeField] private Image _collisionsBarFill;
        [SerializeField] private TMP_Text _collisionsBarValue;
        [SerializeField] private Button _closeButton;

        private Texture2D _chartTexture;
        private Color32[] _pixelBuffer;

        private static readonly Color32 BgColor = new Color32(255, 255, 255, 255);
        private static readonly Color32 GridColor = new Color32(226, 232, 240, 255);
        private static readonly Color32 ZeroAxisColor = new Color32(148, 163, 184, 255);
        private static readonly Color32 RawLineColor = new Color32(147, 197, 253, 255);
        private static readonly Color32 AvgLineColor = new Color32(29, 78, 216, 255);
        private static readonly Color32 SuccessDotColor = new Color32(22, 163, 74, 255);
        private static readonly Color32 FailDotColor = new Color32(220, 38, 38, 255);

        private void Awake()
        {
            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(Hide);
            }

            if (_modalRoot != null)
            {
                _modalRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_chartTexture != null)
            {
                Destroy(_chartTexture);
            }
        }

        public void Show(IReadOnlyList<EpisodeResult> results, string modelLabel, ArenaPreset preset)
        {
            if (_modalRoot == null || results == null || results.Count == 0)
            {
                return;
            }

            _modalRoot.SetActive(true);
            RenderSummary(results, modelLabel, preset);
            RenderRewardChart(results);
        }

        public void Hide()
        {
            if (_modalRoot != null)
            {
                _modalRoot.SetActive(false);
            }
        }

        private void RenderSummary(IReadOnlyList<EpisodeResult> results, string modelLabel, ArenaPreset preset)
        {
            int count = results.Count;
            int successes = 0;
            float rewardSum = 0f;
            float efficiencySum = 0f;
            int collisionSum = 0;

            for (int i = 0; i < count; i++)
            {
                if (results[i].IsSuccess) successes++;
                rewardSum += results[i].TotalReward;
                efficiencySum += results[i].PathEfficiency;
                collisionSum += results[i].Collisions;
            }

            float successPct = (successes * 100f) / count;
            float efficiencyPct = (efficiencySum * 100f) / count;
            float avgReward = rewardSum / count;
            float avgCollisions = (float)collisionSum / count;

            if (_titleText != null)
            {
                _titleText.text = $"Benchmark Results ({count} Episodes)";
            }

            if (_subtitleText != null)
            {
                _subtitleText.text = $"Model: {modelLabel}   |   Map: {preset}   |   Avg Reward: {avgReward:F3}";
            }

            SetBarFill(_successBarFill, successPct / 100f);
            if (_successBarValue != null) _successBarValue.text = $"{successPct:F1}%";

            SetBarFill(_efficiencyBarFill, efficiencyPct / 100f);
            if (_efficiencyBarValue != null) _efficiencyBarValue.text = $"{efficiencyPct:F1}%";

            SetBarFill(_collisionsBarFill, avgCollisions / 5f);
            if (_collisionsBarValue != null) _collisionsBarValue.text = $"{avgCollisions:F2} / 5";
        }

        private static void SetBarFill(Image barImage, float normalizedValue)
        {
            if (barImage == null)
            {
                return;
            }

            float clamped = Mathf.Clamp01(normalizedValue);
            RectTransform rt = barImage.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(clamped, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void RenderRewardChart(IReadOnlyList<EpisodeResult> results)
        {
            EnsureTexture();
            ClearBuffer(BgColor);

            int count = results.Count;
            float minVal = -0.2f;
            float maxVal = 1.0f;
            for (int i = 0; i < count; i++)
            {
                float r = results[i].TotalReward;
                if (r < minVal) minVal = r;
                if (r > maxVal) maxVal = r;
            }

            float pad = Mathf.Max(0.1f, (maxVal - minVal) * 0.08f);
            minVal -= pad;
            maxVal += pad;

            if (_yMaxText != null) _yMaxText.text = $"{maxVal:F2}";
            if (_yMidText != null) _yMidText.text = $"{(maxVal + minVal) * 0.5f:F2}";
            if (_yMinText != null) _yMinText.text = $"{minVal:F2}";
            if (_xEndText != null) _xEndText.text = $"Ep {count}";

            const int leftMargin = 10;
            const int rightMargin = 10;
            const int topMargin = 12;
            const int bottomMargin = 12;
            int plotW = TextureWidth - leftMargin - rightMargin;
            int plotH = TextureHeight - topMargin - bottomMargin;

            for (int g = 0; g <= 4; g++)
            {
                int gy = bottomMargin + (plotH * g) / 4;
                DrawLine(leftMargin, gy, TextureWidth - rightMargin, gy, GridColor, 1);
            }

            for (int g = 0; g <= 5; g++)
            {
                int gx = leftMargin + (plotW * g) / 5;
                DrawLine(gx, bottomMargin, gx, TextureHeight - topMargin, GridColor, 1);
            }

            if (minVal < 0f && maxVal > 0f)
            {
                int zeroY = ValueToY(0f, minVal, maxVal, bottomMargin, plotH);
                DrawLine(leftMargin, zeroY, TextureWidth - rightMargin, zeroY, ZeroAxisColor, 1);
            }

            float[] movingAvg = new float[count];
            float running = 0f;
            for (int i = 0; i < count; i++)
            {
                running += results[i].TotalReward;
                if (i >= MovingAverageWindow)
                {
                    running -= results[i - MovingAverageWindow].TotalReward;
                }
                int win = Mathf.Min(i + 1, MovingAverageWindow);
                movingAvg[i] = running / win;
            }

            for (int i = 1; i < count; i++)
            {
                int x0 = IndexToX(i - 1, count, leftMargin, plotW);
                int x1 = IndexToX(i, count, leftMargin, plotW);
                int y0 = ValueToY(results[i - 1].TotalReward, minVal, maxVal, bottomMargin, plotH);
                int y1 = ValueToY(results[i].TotalReward, minVal, maxVal, bottomMargin, plotH);
                DrawLine(x0, y0, x1, y1, RawLineColor, 1);
            }

            for (int i = 1; i < count; i++)
            {
                int x0 = IndexToX(i - 1, count, leftMargin, plotW);
                int x1 = IndexToX(i, count, leftMargin, plotW);
                int y0 = ValueToY(movingAvg[i - 1], minVal, maxVal, bottomMargin, plotH);
                int y1 = ValueToY(movingAvg[i], minVal, maxVal, bottomMargin, plotH);
                DrawLine(x0, y0, x1, y1, AvgLineColor, 2);
            }

            for (int i = 0; i < count; i++)
            {
                int cx = IndexToX(i, count, leftMargin, plotW);
                int cy = ValueToY(results[i].TotalReward, minVal, maxVal, bottomMargin, plotH);
                DrawDot(cx, cy, 2, results[i].IsSuccess ? SuccessDotColor : FailDotColor);
            }

            _chartTexture.SetPixels32(_pixelBuffer);
            _chartTexture.Apply(updateMipmaps: false);

            if (_rewardChartImage != null)
            {
                _rewardChartImage.texture = _chartTexture;
            }
        }

        private void EnsureTexture()
        {
            if (_chartTexture != null)
            {
                return;
            }

            _chartTexture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
            _pixelBuffer = new Color32[TextureWidth * TextureHeight];
        }

        private void ClearBuffer(Color32 color)
        {
            for (int i = 0; i < _pixelBuffer.Length; i++)
            {
                _pixelBuffer[i] = color;
            }
        }

        private static int IndexToX(int index, int count, int leftMargin, int plotW)
        {
            if (count <= 1) return leftMargin;
            return leftMargin + Mathf.RoundToInt((float)index / (count - 1) * plotW);
        }

        private static int ValueToY(float val, float minVal, float maxVal, int bottomMargin, int plotH)
        {
            float norm = Mathf.InverseLerp(minVal, maxVal, val);
            return bottomMargin + Mathf.RoundToInt(norm * plotH);
        }

        private void DrawLine(int x0, int y0, int x1, int y1, Color32 color, int halfThickness)
        {
            int dx = Mathf.Abs(x1 - x0);
            int dy = Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int err = dx - dy;

            while (true)
            {
                DrawDot(x0, y0, halfThickness - 1, color);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 > -dy)
                {
                    err -= dy;
                    x0 += sx;
                }
                if (e2 < dx)
                {
                    err += dx;
                    y0 += sy;
                }
            }
        }

        private void DrawDot(int cx, int cy, int radius, Color32 color)
        {
            int r = Mathf.Max(0, radius);
            int r2 = r * r;
            for (int dy = -r; dy <= r; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= TextureHeight) continue;
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    int px = cx + dx;
                    if (px < 0 || px >= TextureWidth) continue;
                    _pixelBuffer[py * TextureWidth + px] = color;
                }
            }
        }
    }
}
