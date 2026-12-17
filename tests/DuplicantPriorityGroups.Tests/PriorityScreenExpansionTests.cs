using DuplicantPriorityGroups;
using UnityEngine;
using UnityEngine.UI;
using Xunit;

public sealed class PriorityScreenExpansionTests : IDisposable
{
    private readonly PriorityScreenScenario scenario = new();
    public void Dispose() => scenario.Dispose();

    [Theory]
    [InlineData(1920, 1080, 1, 1)]
    [InlineData(900, 700, 1, 1)]
    [InlineData(1920, 1080, 2, 1.5f)]
    public void ExpansionFitsCanvasAndRestoresStretchedWindowAndLayout(
        float canvasWidth, float canvasHeight, float scaleX, float scaleY)
    {
        RectTransform canvas = scenario.CanvasRect;
        canvas.rect = new Rect(-canvasWidth / 2, -canvasHeight / 2, canvasWidth, canvasHeight);
        canvas.localScale = new Vector3(1.25f, 1.25f, 1);
        var parent = new GameObject("ScaledParent");
        parent.transform.SetParent(canvas, false);
        parent.transform.sizeDelta = new Vector2(canvasWidth, canvasHeight);
        parent.transform.localScale = new Vector3(scaleX, scaleY, 1);
        RectTransform window = scenario.Screen.gameObject.transform;
        window.SetParent(parent.transform, false);
        window.anchorMin = new Vector2(0.1f, 0.2f);
        window.anchorMax = new Vector2(0.9f, 0.8f);
        window.pivot = new Vector2(0.2f, 0.8f);
        window.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1100);
        window.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 700);
        window.anchoredPosition = new Vector2(71, -32);
        RectTransform scroll = scenario.Scroll.gameObject.transform;
        scroll.anchorMin = Vector2.zero;
        scroll.anchorMax = Vector2.one;
        scroll.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 550);
        LayoutElement layout = scroll.gameObject.AddComponent<LayoutElement>();
        layout.minHeight = 123;
        layout.preferredHeight = 456;
        ContentSizeFitter fitter = window.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.MinSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Vector2 originalSize = window.sizeDelta;
        Vector2 originalPosition = window.anchoredPosition;
        Vector2 originalScrollSize = scroll.sizeDelta;
        var expansion = new PriorityScreenExpansion(scenario.Screen);

        for (int cycle = 0; cycle < 2; cycle++)
        {
            expansion.Toggle();

            Assert.True(expansion.Expanded);
            Vector3 bottomLeft = window.TransformPoint(new Vector3(window.rect.xMin, window.rect.yMin, 0));
            Vector3 topRight = window.TransformPoint(new Vector3(window.rect.xMax, window.rect.yMax, 0));
            Vector3 expectedBottom = canvas.TransformPoint(new Vector3(canvas.rect.xMin + 40, canvas.rect.yMin + 80, 0));
            Vector3 expectedTop = canvas.TransformPoint(new Vector3(canvas.rect.xMax - 40, canvas.rect.yMax - 80, 0));
            Assert.Equal(expectedBottom.x, bottomLeft.x, 3);
            Assert.Equal(expectedBottom.y, bottomLeft.y, 3);
            Assert.Equal(expectedTop.x, topRight.x, 3);
            Assert.Equal(expectedTop.y, topRight.y, 3);
            Assert.Equal(window.rect.height - 150, scroll.rect.height, 3);
            Assert.Equal(ContentSizeFitter.FitMode.Unconstrained, fitter.horizontalFit);
            Assert.Equal(ContentSizeFitter.FitMode.Unconstrained, fitter.verticalFit);

            expansion.Toggle();

            Assert.False(expansion.Expanded);
            Assert.Equal(originalSize, window.sizeDelta);
            Assert.Equal(originalPosition, window.anchoredPosition);
            Assert.Equal(originalScrollSize, scroll.sizeDelta);
            Assert.Equal(1100, window.rect.width, 3);
            Assert.Equal(700, window.rect.height, 3);
            Assert.Equal(123, layout.minHeight);
            Assert.Equal(456, layout.preferredHeight);
            Assert.Equal(ContentSizeFitter.FitMode.MinSize, fitter.horizontalFit);
            Assert.Equal(ContentSizeFitter.FitMode.PreferredSize, fitter.verticalFit);
        }
    }

    [Fact]
    public void ToolbarButtonTogglesExpansionAndRestoresItsLabel()
    {
        GameObject button = PriorityScreenScenario.Find(scenario.Screen.gameObject, "ExpandPriorities");
        button.GetComponent<KButton>().Click();
        Assert.Equal("Restore Size", button.GetComponentInChildren<TMPro.TMP_Text>().text);

        button.GetComponent<KButton>().Click();

        Assert.Equal("Expand", button.GetComponentInChildren<TMPro.TMP_Text>().text);
    }
}
