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
        layout.flexibleHeight = 2;
        ContentSizeFitter fitter = window.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.MinSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ContentSizeFitter scrollFitter = scroll.gameObject.AddComponent<ContentSizeFitter>();
        scrollFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var header = (RectTransform)scenario.Screen.header_content_transform;
        header.anchorMin = Vector2.zero;
        header.anchorMax = Vector2.one;
        header.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 56);
        Vector2 originalHeaderSize = header.sizeDelta;
        LayoutElement headerLayout = header.gameObject.AddComponent<LayoutElement>();
        headerLayout.minHeight = 24;
        headerLayout.preferredHeight = 56;
        headerLayout.flexibleHeight = 1;
        headerLayout.layoutPriority = 3;
        Vector2 originalSize = window.sizeDelta;
        Vector2 originalPosition = window.anchoredPosition;
        Vector2 originalScrollSize = scroll.sizeDelta;
        Vector3 originalScale = window.localScale;
        var expansion = new PriorityScreenExpansion(scenario.Screen);

        for (int cycle = 0; cycle < 2; cycle++)
        {
            expansion.Toggle();

            Assert.True(expansion.Expanded);
            Vector3 bottomLeft = window.TransformPoint(new Vector3(window.rect.xMin, window.rect.yMin, 0));
            Vector3 topRight = window.TransformPoint(new Vector3(window.rect.xMax, window.rect.yMax, 0));
            Vector3 expectedBottom = canvas.TransformPoint(new Vector3(canvas.rect.xMin + 40, canvas.rect.yMin + 80, 0));
            Vector3 expectedTop = canvas.TransformPoint(new Vector3(canvas.rect.xMax - 40, canvas.rect.yMax - 80, 0));
            Assert.True(bottomLeft.x >= expectedBottom.x - 0.001f);
            Assert.Equal(expectedBottom.y, bottomLeft.y, 3);
            Assert.True(topRight.x <= expectedTop.x + 0.001f);
            Assert.Equal(expectedTop.y, topRight.y, 3);
            Assert.Equal(window.rect.height - 150, scroll.rect.height, 3);
            Assert.Equal(1100, window.rect.width, 3);
            Assert.Equal(scroll.rect.height, layout.minHeight);
            Assert.Equal(0, layout.flexibleHeight);
            Assert.True(window.GetComponent<LayoutElement>().ignoreLayout);
            Assert.Equal(ContentSizeFitter.FitMode.Unconstrained, scrollFitter.verticalFit);
            Assert.Equal(ContentSizeFitter.FitMode.Unconstrained, fitter.horizontalFit);
            Assert.Equal(ContentSizeFitter.FitMode.Unconstrained, fitter.verticalFit);
            Assert.Equal(56, header.rect.height, 3);
            Assert.Equal(0, headerLayout.flexibleHeight);
            Assert.False(window.GetComponent<VerticalLayoutGroup>().childForceExpandHeight);

            expansion.Toggle();

            Assert.False(expansion.Expanded);
            Assert.Equal(originalSize, window.sizeDelta);
            Assert.Equal(originalPosition, window.anchoredPosition);
            Assert.Equal(originalScrollSize, scroll.sizeDelta);
            Assert.Equal(originalScale, window.localScale);
            Assert.Equal(1100, window.rect.width, 3);
            Assert.Equal(700, window.rect.height, 3);
            Assert.Equal(123, layout.minHeight);
            Assert.Equal(456, layout.preferredHeight);
            Assert.Equal(2, layout.flexibleHeight);
            Assert.Equal(ContentSizeFitter.FitMode.MinSize, fitter.horizontalFit);
            Assert.Equal(ContentSizeFitter.FitMode.PreferredSize, fitter.verticalFit);
            Assert.False(window.GetComponent<LayoutElement>().ignoreLayout);
            Assert.Equal(ContentSizeFitter.FitMode.PreferredSize, scrollFitter.verticalFit);
            Assert.Equal(originalHeaderSize, header.sizeDelta);
            Assert.Equal(24, headerLayout.minHeight);
            Assert.Equal(56, headerLayout.preferredHeight);
            Assert.Equal(1, headerLayout.flexibleHeight);
            Assert.Equal(3, headerLayout.layoutPriority);
            Assert.True(window.GetComponent<VerticalLayoutGroup>().childForceExpandHeight);
        }
    }

    [Fact]
    public void ToolbarSitsInTitleBarLeftOfCloseButtonAndTogglesExpansion()
    {
        GameObject button = PriorityScreenScenario.Find(scenario.Screen.gameObject, "ExpandPriorities");
        var toolbar = (RectTransform)button.transform.parent;
        Assert.Same(scenario.Screen.CloseButton.transform.parent, toolbar.parent);
        Assert.True(toolbar.GetComponent<LayoutElement>().ignoreLayout);
        Assert.Equal(1, toolbar.pivot.x);
        Assert.Equal(259, toolbar.localPosition.x, 3);
        Assert.Equal(0, toolbar.localPosition.y, 3);

        scenario.Screen.CloseButton.transform.localPosition = new Vector3(200, 5, 0);
        PriorityScreenScenario.Lifecycle(scenario.Owner, "Update");

        Assert.Equal(179, toolbar.localPosition.x, 3);
        Assert.Equal(5, toolbar.localPosition.y, 3);
        button.GetComponent<KButton>().Click();
        Assert.Equal("Restore Size", button.GetComponentInChildren<TMPro.TMP_Text>().text);

        button.GetComponent<KButton>().Click();

        Assert.Equal("Expand", button.GetComponentInChildren<TMPro.TMP_Text>().text);
    }

    [Fact]
    public void ExpansionKeepsMinimumTableWidthRatherThanClippingColumns()
    {
        RectTransform window = scenario.Screen.gameObject.transform;
        window.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 900);
        window.gameObject.AddComponent<LayoutElement>().minWidth = 2000;
        var expansion = new PriorityScreenExpansion(scenario.Screen);

        expansion.Toggle();

        Assert.Equal(2000, window.rect.width);
        Assert.True(window.localScale.x < 1);
        Vector3 left = scenario.CanvasRect.InverseTransformPoint(
            window.TransformPoint(new Vector3(window.rect.xMin, 0, 0)));
        Vector3 right = scenario.CanvasRect.InverseTransformPoint(
            window.TransformPoint(new Vector3(window.rect.xMax, 0, 0)));
        Assert.Equal(40, left.x, 3);
        Assert.Equal(1880, right.x, 3);

        expansion.Toggle();

        Assert.Equal(900, window.rect.width);
        Assert.Equal(Vector3.one, window.localScale);
    }

    [Fact]
    public void ExpansionGrowsTheContainerThatHoldsTheListSoRowsStayInside()
    {
        RectTransform window = scenario.Screen.gameObject.transform;
        window.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 700);
        RectTransform scroll = scenario.Scroll.gameObject.transform;
        var container = new GameObject("ScrollContainer");
        container.transform.SetParent(window, false);
        container.transform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 500);
        LayoutElement fixedHeight = container.AddComponent<LayoutElement>();
        fixedHeight.preferredHeight = 500;
        scroll.SetParent(container.transform, false);
        scroll.anchorMin = Vector2.zero;
        scroll.anchorMax = Vector2.one;
        scroll.sizeDelta = Vector2.zero;
        var expansion = new PriorityScreenExpansion(scenario.Screen);

        expansion.Toggle();

        float extra = window.rect.height - 700;
        Assert.True(extra > 0);
        Assert.Equal(500 + extra, container.transform.rect.height, 3);
        Assert.Equal(500 + extra, fixedHeight.preferredHeight, 3);
        Assert.Equal(container.transform.rect.height, scroll.rect.height, 3);

        expansion.Toggle();

        Assert.Equal(500, container.transform.rect.height, 3);
        Assert.Equal(500, fixedHeight.preferredHeight);
        Assert.Equal(Vector2.zero, scroll.sizeDelta);
    }

    [Fact]
    public void HidingAnExpandedScreenRestoresItsSizeAndButton()
    {
        RectTransform window = scenario.Screen.gameObject.transform;
        Vector2 original = window.sizeDelta;
        GameObject button = PriorityScreenScenario.Find(scenario.Screen.gameObject, "ExpandPriorities");
        button.GetComponent<KButton>().Click();

        scenario.Owner.ScreenHidden();

        Assert.Equal(original, window.sizeDelta);
        Assert.Equal("Expand", button.GetComponentInChildren<TMPro.TMP_Text>().text);
        Assert.False(window.GetComponent<LayoutElement>().ignoreLayout);
    }
}
