using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using bms_editer.Models;
using bms_editer.Services;

namespace bms_editer.Views.Controls;

public sealed partial class NoteGridControl
{
    // 노트 그림을 그린다. 그림은 가로·세로 중 긴 쪽을 지름에 맞추고 비율은 유지한다.
    // diameter 는 배율을 곱하기 전 크기이고, 레인 폭을 넘지 않게 자른다.
    private void DrawNoteIcon(DrawingContext context, NoteIcon icon, Point center, double diameter, double laneThickness, bool showSpeed)
    {
        var size = Math.Min(diameter * icon.Scale, laneThickness - 2);
        var image = icon.Image;
        var scale = size / Math.Max(image.PixelSize.Width, image.PixelSize.Height);
        var width = image.PixelSize.Width * scale;
        var height = image.PixelSize.Height * scale;

        context.DrawImage(image, new Rect(0, 0, image.PixelSize.Width, image.PixelSize.Height),
            new Rect(center.X - (width / 2), center.Y - (height / 2), width, height));

        // 방향 삼각형만 얹는다. 속도 동그라미를 같이 깔았더니 삼각형 방향이 흐려져 되돌렸다(AGENTS.md Dead Ends).
        if (icon.Direction != NoteDirection.None)
        {
            // 그림의 오른쪽 위 구석(여백이 있으면 그림 바깥쪽, 날개를 덜 가리도록 위쪽으로 배치).
            var half = Math.Min(4.5, (laneThickness - 2) / 4);
            var badge = new Point(
                Math.Min(center.X + (width / 2) + 1, center.X + (laneThickness / 2) - half - 1),
                center.Y - (height / 2) + (half * 0.4));

            using (context.PushTransform(Matrix.CreateTranslation(badge.X, badge.Y)))
                context.DrawGeometry(DirectionBadgeBrush, DirectionBadgePen, GetDirectionBadge(icon.Direction, half));
        }

        if (showSpeed && icon.Speed is { } speed)
            DrawSpeedBadge(context, speed, center, width, height, laneThickness);

        if (icon.Marker != BossMarker.None)
            DrawBossMarker(context, icon.Marker, center, width, height, laneThickness);
    }

    // 방향 삼각형. 크기는 레인 폭으로만 정해져서, 노트마다 새로 만들지 않고 두 장을 돌려 쓴다.
    private StreamGeometry? _directionBadgeUp;
    private StreamGeometry? _directionBadgeDown;
    private double _directionBadgeHalf;

    private StreamGeometry GetDirectionBadge(NoteDirection direction, double half)
    {
        if (half != _directionBadgeHalf)
        {
            _directionBadgeUp = null;
            _directionBadgeDown = null;
            _directionBadgeHalf = half;
        }

        return direction == NoteDirection.Up
            ? _directionBadgeUp ??= CreateDirectionBadge(-half, half)
            : _directionBadgeDown ??= CreateDirectionBadge(half, half);
    }

    private static StreamGeometry CreateDirectionBadge(double tip, double half)
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.BeginFigure(new Point(0, tip), true);
        ctx.LineTo(new Point(half, -tip));
        ctx.LineTo(new Point(-half, -tip));
        ctx.EndFigure(true);
        return geometry;
    }

    // 보스 그림 오른쪽 위 바깥에 작은 이름표를 붙인다. 보스 연출 노트에는 방향 삼각형이 붙지 않아서 겹치지 않는다.
    private void DrawBossMarker(DrawingContext context, BossMarker marker, Point center, double width, double height, double laneThickness)
    {
        var (label, brush) = marker switch
        {
            BossMarker.Enter => ("등장", BossEnterBrush),
            BossMarker.Exit => ("퇴장", BossExitBrush),
            BossMarker.CloseAttack => ("근접", BossCloseAttackBrush),
            BossMarker.Start => ("시작", BossStartBrush),
            BossMarker.SwitchTo2 => ("1→2", BossSwitchBrush),
            BossMarker.SwitchTo1 => ("2→1", BossSwitchBrush),
            BossMarker.Sandbag or BossMarker.SandbagExit => ("샌드백", BossSandbagBrush),
            _ => ("끝", BossEndBrush),
        };

        var text = GetOrCreateBossMarkerText(label);
        var padX = 3.0;
        var tagWidth = text.Width + (padX * 2);
        var tagHeight = text.Height + 1;
        // 가로 뷰에서는 시간축 여유가 충분하므로 그림 오른쪽 바깥에 두어 좁은 보스도 가리지 않는다.
        // 세로 뷰에서는 옆 레인을 침범하지 않게 레인 안쪽으로 맞춘다.
        var left = IsHorizontalView
            ? center.X + (width / 2) + BossMarkerGap
            : Math.Min(center.X + (width / 2) + BossMarkerGap, center.X + (laneThickness / 2) - tagWidth - 1);
        var top = center.Y - (height / 2);
        var rect = new Rect(left, top, tagWidth, tagHeight);

        context.DrawRectangle(brush, BossMarkerPen, rect, 3, 3);
        context.DrawText(text, new Point(left + padX, top + 0.5));

        if (marker == BossMarker.SandbagExit)
            DrawBossExitArrow(context, center, width, laneThickness, rect.Bottom);
    }

    // 연타 후 자동 퇴장하는 보스 샌드백(xx0114)은 "샌드백" 이름표 아래에 오른쪽을 가리키는 금색 화살표를 붙여 구분한다.
    private const double BossExitArrowWidth = 16.0;
    private const double BossExitArrowHeight = 12.0;
    private static readonly IBrush BossExitArrowBrush = new ImmutableSolidColorBrush(Color.FromRgb(255, 215, 0));
    private StreamGeometry? _bossExitArrow;

    private void DrawBossExitArrow(DrawingContext context, Point center, double width, double laneThickness, double tagBottom)
    {
        var arrowLeft = IsHorizontalView
            ? center.X + (width / 2) + BossMarkerGap
            : Math.Min(center.X + (width / 2) + BossMarkerGap, center.X + (laneThickness / 2) - BossExitArrowWidth - 1);
        var arrowTop = tagBottom + 2;

        using (context.PushTransform(Matrix.CreateTranslation(arrowLeft, arrowTop)))
            context.DrawGeometry(BossExitArrowBrush, BossMarkerPen, _bossExitArrow ??= CreateBossExitArrow());
    }

    private static StreamGeometry CreateBossExitArrow()
    {
        const double w = BossExitArrowWidth;
        const double h = BossExitArrowHeight;
        const double midY = h / 2.0;
        const double shaftHalf = h * 0.22;
        const double headStartX = w * 0.48;

        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.BeginFigure(new Point(0, midY - shaftHalf), true);
        ctx.LineTo(new Point(headStartX, midY - shaftHalf));
        ctx.LineTo(new Point(headStartX, 0));
        ctx.LineTo(new Point(w, midY));
        ctx.LineTo(new Point(headStartX, h));
        ctx.LineTo(new Point(headStartX, midY + shaftHalf));
        ctx.LineTo(new Point(0, midY + shaftHalf));
        ctx.EndFigure(true);
        return geometry;
    }

    // 이름표 왼쪽 끝을 보스 그림 오른쪽 끝에서 이만큼 띄워 배치한다.
    private const double BossMarkerGap = 2;

    private static readonly IPen BossMarkerPen = new ImmutablePen(Brushes.Black.ToImmutable(), 1);
    private static readonly IBrush BossEnterBrush = new ImmutableSolidColorBrush(Color.FromRgb(60, 190, 90));
    private static readonly IBrush BossExitBrush = new ImmutableSolidColorBrush(Color.FromRgb(210, 80, 80));
    private static readonly IBrush BossCloseAttackBrush = new ImmutableSolidColorBrush(Color.FromRgb(165, 85, 225));
    private static readonly IBrush BossStartBrush = new ImmutableSolidColorBrush(Color.FromRgb(60, 140, 230));
    private static readonly IBrush BossEndBrush = new ImmutableSolidColorBrush(Color.FromRgb(230, 150, 40));
    private static readonly IBrush BossSwitchBrush = new ImmutableSolidColorBrush(Color.FromRgb(45, 175, 185));
    private static readonly IBrush BossSandbagBrush = new ImmutableSolidColorBrush(Color.FromRgb(235, 75, 160));
    private static readonly RenderOptions IconRenderOptions = new() { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality };
    private static readonly Typeface BadgeTypeface = new(LaneHeaderTypeface.FontFamily, FontStyle.Normal, FontWeight.Bold);
    private readonly Dictionary<string, FormattedText> _bossMarkerTextCache = new();

    private FormattedText GetOrCreateBossMarkerText(string label)
    {
        if (!_bossMarkerTextCache.TryGetValue(label, out var text))
        {
            text = new FormattedText(label, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                BadgeTypeface, 10.0, Brushes.White);
            _bossMarkerTextCache[label] = text;
        }

        return text;
    }

    private static readonly IBrush DirectionBadgeBrush = new ImmutableSolidColorBrush(Color.FromRgb(255, 230, 60));
    private static readonly IPen DirectionBadgePen = new ImmutablePen(Brushes.Black.ToImmutable(), 1);
    private static readonly IBrush Speed1Brush = new ImmutableSolidColorBrush(Color.FromRgb(60, 170, 95));
    private static readonly IBrush Speed2Brush = new ImmutableSolidColorBrush(Color.FromRgb(55, 135, 225));
    private static readonly IBrush Speed3Brush = new ImmutableSolidColorBrush(Color.FromRgb(225, 85, 65));
    private readonly FormattedText?[] _speedBadgeTextCache = new FormattedText?[4];

    // 오른쪽 위 구석(방향 삼각형/보스 이름표)을 피해서 그림 왼쪽 위 구석에 속도 숫자(1~3) 배지를 붙인다.
    private void DrawSpeedBadge(DrawingContext context, int speed, Point center, double width, double height, double laneThickness)
    {
        var clamped = Math.Clamp(speed, 1, 3);
        var text = _speedBadgeTextCache[clamped] ??= new FormattedText(
            clamped.ToString(System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            BadgeTypeface,
            10.0,
            Brushes.White);

        var brush = clamped switch
        {
            1 => Speed1Brush,
            2 => Speed2Brush,
            _ => Speed3Brush,
        };

        const double padX = 3.0;
        var tagWidth = text.Width + (padX * 2);
        var tagHeight = text.Height + 1;
        var left = Math.Max(center.X - (width / 2), center.X - (laneThickness / 2) + 1);
        var top = center.Y - (height / 2);
        var rect = new Rect(left, top, tagWidth, tagHeight);

        context.DrawRectangle(brush, BossMarkerPen, rect, 3, 3);
        context.DrawText(text, new Point(left + padX, top + 0.5));
    }
}
