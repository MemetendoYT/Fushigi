using DiscordRPC;
using Fushigi.actor_pack.components;
using Fushigi.course;
using Fushigi.gl;
using Fushigi.ui.undo;
using Fushigi.ui.widgets;
using Fushigi.util;
using ImGuiNET;
using System;
using System.Drawing;
using System.Numerics;

namespace Fushigi.ui.SceneObjects.bgunit
{
    internal class BGUnitRailSceneObj(CourseUnit unit, BGUnitRail rail, bool isBelt)
    {
        public static bool rebuildTiles = false;
        public static uint Color_Default = 0xFFFFFFFF;
        public static uint Color_SelectionEdit = ImGui.ColorConvertFloat4ToU32(new(0.84f, .437f, .437f, 1));
        public static uint Color_SlopeError = 0xFF0000FF;
        private static (Vector3 pos, int index)? addPointPos;
        public static List<BGUnitRail.RailPoint> pointsToDelete = new();
 
        public static void InsertPoint(CourseAreaEditContext ctx, BGUnitRail.RailPoint point, int index, BGUnitRail rail, LevelViewport viewport)
        {
            ctx.DeselectAll();
            ctx.CommitAction(rail.Points.RevertableInsert(point, index,
                $"{IconUtil.ICON_PLUS_CIRCLE} Terrain Point Insert"));
            rebuildUnit(rail.mCourseUnit);
            ctx.Select(point);
            viewport.mHoveredObject = point;
        }

        private static bool HitTest(LevelViewport viewport, BGUnitRail rail)
        {
            return MathUtil.HitTestLineLoopPoint(GetPoints(viewport, rail), 10f,
                    ImGui.GetMousePos());
        }

        private static (Vector3 pos, int index)? EvaluateAddPointPos(CourseAreaEditContext ctx, LevelViewport viewport, BGUnitRail rail)
        {
            if (!ImGui.GetIO().KeyAlt || !ctx.IsSelected(rail))
                return null;

            Vector3 posVec = viewport.ScreenToWorld(ImGui.GetMousePos());
            Vector3 pos;
            if (ImGui.GetIO().KeyShift)
            {
                pos = new(
                MathF.Round(posVec.X * 2, MidpointRounding.AwayFromZero) / 2,
                MathF.Round(posVec.Y * 2, MidpointRounding.AwayFromZero) / 2,
                rail.mCourseUnit.mModelType switch
                {
                    CourseUnit.ModelType.Solid => 0,
                    CourseUnit.ModelType.SemiSolid => -2,
                    CourseUnit.ModelType.NoCollision => -4,
                    CourseUnit.ModelType.Bridge => -2,
                    _ => 0
                });
            }
            else
            {
                pos = new(
                      MathF.Round(posVec.X, MidpointRounding.AwayFromZero),
                      MathF.Round(posVec.Y, MidpointRounding.AwayFromZero),
                      rail.mCourseUnit.mModelType switch
                      {
                          CourseUnit.ModelType.Solid => 0,
                          CourseUnit.ModelType.SemiSolid => -2,
                          CourseUnit.ModelType.NoCollision => -4,
                          CourseUnit.ModelType.Bridge => -2,
                          _ => 0
                      });
            }
            if (rail.Points.Count == 0)
                return (pos, 0);

            if (rail.Points.Count == 1)
                return (pos, 1);


            //find best index to insert at (minimizing distance)

            var min = (distance: float.PositiveInfinity, index: 0);

            int segmentCount = rail.Points.Count;
            if (!rail.IsClosed)
                segmentCount--;

            Vector3 pointA, pointB;

            for (int i = 0; i < segmentCount; i++)
            {
                pointA = rail.Points[i].mTranslation;
                pointB = rail.Points.GetWrapped(i + 1).mTranslation;
                var seg = pointB - pointA;
                float segLenSq = seg.LengthSquared();
                if (segLenSq < 0.0001f)
                    continue;
                float t = Vector3.Dot(pos - pointA, seg) / segLenSq;
                float tClamped = Math.Clamp(t, 0f, 1f);
                var closest = pointA + seg * tClamped;
                float distance = Vector3.Distance(pos, closest);
                distance += 0.001f * (Vector3.Distance(pos, pointA) + Vector3.Distance(pos, pointB) - MathF.Sqrt(segLenSq));

                if (distance <= min.distance)
                    min = (distance, i + 1);
            }

            if (rail.IsClosed)
            {
                if (min.distance == float.PositiveInfinity)
                    return null;

                return (pos, min.index);
            }

            //!rail is not closed here

            //prefer appending/prepending
            //only allow inserting in the middle if the point is close enough to or on the edge
            if (min.distance < 1)
                return (pos, min.index);


            pointA = rail.Points[0].mTranslation;
            pointB = rail.Points[^1].mTranslation;
            if (Vector3.Distance(pointA, pos) < Vector3.Distance(pointB, pos))
                return (pos, 0);
            else
                return (pos, rail.Points.Count);
        }
        internal static void DeleteUnitPoints(CourseAreaEditContext mEditContext, List<BGUnitRail.RailPoint> railPoints)
        {
            //pointsToDelete.AddRange(railPoints);
            foreach (var point in railPoints)
            {
                //if (!point.mRail.Points.Contains(point))
                //    continue;

                mEditContext.CommitAction(point.mRail.Points.RevertableRemove(point));
                rebuildUnit(point.mRail.mCourseUnit);
            }

            //pointsToDelete.Clear();
        }

        public static void OnMouseDown(CourseAreaEditContext ctx, LevelViewport viewport, BGUnitRail rail)
        {

            if (!ctx.IsSelected(rail))
                return;

            var mouseDownPos = viewport.ScreenToWorld(ImGui.GetMousePos());

            if (addPointPos.TryGetValue(out var addPos))
            {
                //DeselectAll(ctx, rail);
                InsertPoint(ctx, new BGUnitRail.RailPoint(rail, addPos.pos), addPos.index, rail, viewport);
            }
            else
            {
                /*if (!ImGui.GetIO().KeyCtrl && !ImGui.GetIO().KeyShift)
                    DeselectAll(ctx);*/
            }
            var mouseDown = true;
        }

        private static Vector2[] GetPoints(LevelViewport viewport, BGUnitRail rail)
        {
            Vector2[] points = new Vector2[rail.Points.Count];
            for (int i = 0; i < rail.Points.Count; i++)
            {
                Vector3 p = rail.Points[i].mTranslation;
                points[i] = viewport.WorldToScreen(new(p.X, p.Y, p.Z));
            }
            return points;
        }


        public static void DrawBGUnitLines(CourseAreaEditContext ctx, LevelViewport viewport, ImDrawListPtr dl, BGUnitRail rail, bool isBelt)
        {
            BGUnitRail.RailPoint point = null;

            bool isNewHoveredObj = false;
            addPointPos = EvaluateAddPointPos(ctx, viewport, rail);

            if ((addPointPos.HasValue && ctx.IsSelected(rail)) || (!isBelt && HitTest(viewport, rail)))
                isNewHoveredObj = true;

            bool isSelected = ctx.IsSelected(rail);

            if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                OnMouseDown(ctx, viewport, rail);

            float lineThickness = 3.5f;

            int pointCount = rail.Points.Count;

            // Cache screen positions so each point only gets transformed once.
            Vector2[] screenPositions = new Vector2[pointCount];

            for (int i = 0; i < pointCount; i++)
                screenPositions[i] = viewport.WorldToScreen(rail.Points[i].mTranslation);

            for (int i = 0; i < pointCount; i++)
            {
                Vector3 pos = rail.Points[i].mTranslation;

                Vector3 nextPos;

                int nextIndex = i + 1;

                if (nextIndex < pointCount)
                {
                    nextPos = rail.Points[nextIndex].mTranslation;
                }
                else if (rail.IsClosed)
                {
                    nextIndex = 0;
                    nextPos = rail.Points[0].mTranslation;
                }
                else
                {
                    continue;
                }

                Vector2 pos2D = screenPositions[i];
                Vector2 nextPos2D = screenPositions[nextIndex];

                uint lineColor = IsValidAngle(new Vector2(pos.X, pos.Y), new Vector2(nextPos.X, nextPos.Y))
                    ? Color_Default
                    : Color_SlopeError;

                if (isSelected && lineColor != Color_SlopeError)
                    lineColor = Color_SelectionEdit;

                if (isBelt)
                {
                    Vector2 bottomPos2D = viewport.WorldToScreen(pos - Vector3.UnitY * 0.5f);
                    Vector2 bottomNextPos2D = viewport.WorldToScreen(nextPos - Vector3.UnitY * 0.5f);

                    if (MathUtil.HitTestConvexQuad(pos2D, nextPos2D, bottomNextPos2D, bottomPos2D, ImGui.GetMousePos()))
                        isNewHoveredObj = true;

                    if (isNewHoveredObj)
                        lineThickness = 5.5f;

                    dl.AddQuadFilled(pos2D, nextPos2D, bottomNextPos2D, bottomPos2D, lineColor & 0x00FFFFFF | 0x55000000);
                    dl.AddQuad(pos2D, nextPos2D, bottomNextPos2D, bottomPos2D, lineColor, lineThickness - 1);
                }
                else
                {
                    if (isNewHoveredObj)
                        lineThickness = 5.5f;

                    dl.AddLine(pos2D, nextPos2D, lineColor, lineThickness);
                }

                if (isNewHoveredObj)
                    viewport.mHoveredObject = rail;

                if (isSelected)
                {
                    Vector3 dist = nextPos - pos;
                    float angleInRadian = MathF.Atan2(dist.Y, dist.X);
                    var rotation = Matrix4x4.CreateRotationZ(angleInRadian);

                    Vector3 line = Vector3.TransformNormal(new Vector3(0, 1f, 0), rotation);

                    Vector2 arrowStart = viewport.WorldToScreen(pos + dist / 2f);
                    Vector2 arrowEnd = viewport.WorldToScreen(pos + dist / 2f + line);

                    uint arrowColor = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, 0.5f));

                    dl.AddLine(arrowStart, arrowEnd, arrowColor, lineThickness);

                    if (ImGui.IsKeyPressed(ImGuiKey.A) && ImGui.GetIO().KeyCtrl)
                        SelectAllPoints(ctx, rail);
                }
            }

            if (addPointPos.TryGetValue(out var addPos))
            {
                Vector2 pos2D = viewport.WorldToScreen(addPos.pos);

                if (pointCount > 0)
                {
                    int index = addPos.index;

                    Vector3 pointAVec = rail.Points.GetWrapped(index - 1).mTranslation;
                    Vector3 pointBVec = rail.Points.GetWrapped(index).mTranslation;

                    Vector2 pointA = viewport.WorldToScreen(pointAVec);
                    Vector2 pointB = viewport.WorldToScreen(pointBVec);
                    Vector2 pointC = pos2D;

                    ImGui.SetTooltip($"X: {addPos.pos.X - pointAVec.X}, Y: {addPos.pos.Y - pointAVec.Y}");

                    if (!isBelt)
                        dl.AddTriangleFilled(pointA, pointB, pointC, 0x99FFFFFF);

                    if (rail.IsClosed || index > 0)
                        dl.AddLine(pointA, pointC, 0xFFFFFFFF, 2.5f);

                    if (rail.IsClosed || index < pointCount)
                        dl.AddLine(pointB, pointC, 0xFFFFFFFF, 2.5f);

                    if (!rail.IsClosed)
                    {
                        if (index == 0)
                            ImGui.SetTooltip("Prepend point");
                        else if (index == pointCount)
                            ImGui.SetTooltip("Append point");
                        else
                            ImGui.SetTooltip("Insert point");
                    }
                }

                dl.AddCircleFilled(pos2D, 8.5f, 0xFFFFFFFF);
            }
        }

        private static bool IsValidAngle(Vector2 point1, Vector2 point2)
        {
            var dist = point2 - point1;
            var angleInRadian = MathF.Atan2(dist.Y, dist.X); //angle in radian
            var angle = angleInRadian * (180.0f / (float)Math.PI); //to degrees

            bool isCorrectDist = (MathF.Abs(MathF.Round(dist.X) - dist.X) <= 0.01) && (MathF.Abs(MathF.Round(dist.Y) - dist.Y) <= 0.01);

            //TODO improve check and simplify

            //The game supports 30 and 45 degree angle variants
            //Then ground (0) and wall (90)
            float[] validAngles = new float[]
            {
                0, -0,
                27, -27,
                45, -45,
                90, -90,
                135,-135,
                153,-153,
                180,-180,
            };

            return validAngles.Contains(MathF.Round(angle)) && isCorrectDist;
        }

        public static void rebuildUnit(CourseUnit unit)
        {
            unit.GenerateTileSubUnits();
            //unit.GenerateCorrectTiles();
            rebuildTiles = true;
        }


        public static void SelectAllPoints(CourseAreaEditContext ctx, BGUnitRail mRail)
        {
                foreach (var newPoint in mRail.Points)
                    ctx.Select(newPoint);       
        }

        public static bool IsBGUnitActor(CourseActor actor)
        {
            string name = actor.mPackName;
            return name.Contains("BgUnit") && !name.Contains("Part") && !name.Contains("Through");
        }

        public static void DrawBGUnitPoints(CourseAreaEditContext ctx, LevelViewport viewport, ImDrawListPtr dl, BGUnitRail.RailPoint point)
        {
            Vector2 pos2D = viewport.WorldToScreen(point.mTranslation);

            uint color = 0xFFFFFFFF;

            if (ctx.IsSelected(point))
                color = ImGui.ColorConvertFloat4ToU32(new(0.84f, .437f, .437f, 1));

            dl.AddCircleFilled(pos2D, 10.0f, color);

            Vector2 mousePos = ImGui.GetMousePos();
            Vector2 delta = mousePos - pos2D;

            bool isHovered = delta.X * delta.X + delta.Y * delta.Y < 100.0f;

            if (isHovered)
            {
                dl.AddCircle(pos2D, 15.0f, color, 10, 1.5f);
                viewport.mHoveredObject = point;
            }

            if (viewport.mMultiSelecting)
            {
                float pntX = point.mTranslation.X;
                float pntY = point.mTranslation.Y;

                viewport.isInMultiSelectBox(new Vector2(pntX, pntY), point);
            }
        }
    }
}