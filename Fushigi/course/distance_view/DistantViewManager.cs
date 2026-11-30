using Fushigi.gl;
using Fushigi.param;
using Fushigi.ui;
using Fushigi.ui.undo;
using Fushigi.util;
using System.Numerics;


namespace Fushigi.course.distance_view
{
    public class DistantViewManager
    {
        private Dictionary<string, Matrix4x4> LayerMatrices = new Dictionary<string, Matrix4x4>();
        public DVLayerParamTable ParamTable = new DVLayerParamTable();

        public CourseActor DVLocator;

        public float ScrollSpeedX = -0.025f;
        public float ScrollSpeedY = 0f;

        public DistantViewManager(CourseArea area)
        {
            PrepareDVLocator(area);
        }

        public void PrepareDVLocator(CourseArea area)
        {
            ParamTable.LoadDefault();

            CheckForDVLocator(area, false);

            LayerMatrices.Clear();
            foreach (var layer in this.ParamTable.Layers)
                LayerMatrices.Add(layer.Key, Matrix4x4.Identity);
        }

        internal void CheckForDVLocator(CourseArea area, bool commit, CourseAreaEditContext mEditContext = null)
        {
            foreach (var actor in area.GetActors())
            {
                if (actor.mPackName == "DVBasePosLocator")
                {
                    Reload(actor, commit, mEditContext);
                }
            }
        }

        internal void Reload(CourseActor actor, bool commit, CourseAreaEditContext mEditContext = null)
        {
            float oldScrollSpeedX = ScrollSpeedX;
            float oldScrollSpeedY = ScrollSpeedY;
            DVLayerParamTable oldParamTable = ParamTable;

            DVLocator = actor;
            
            if (DVLocator.mActorParameters.ContainsKey("TimeScrollRateX"))
                ScrollSpeedX = (float)DVLocator.mActorParameters["TimeScrollRateX"];

            if (DVLocator.mActorParameters.ContainsKey("TimeScrollRateY"))
                ScrollSpeedY = (float)DVLocator.mActorParameters["TimeScrollRateY"];

            if (DVLocator.mActorParameters.ContainsKey("DVLayerParamName"))
            {
                string layer_param = (string)DVLocator.mActorParameters["DVLayerParamName"];
                if (!string.IsNullOrEmpty(layer_param))
                {
                    var newTable = new DVLayerParamTable();
                    newTable.Load(layer_param);
                    ParamTable = newTable;
                }
            }

            if (commit)
            {
                mEditContext.CommitAction(new PropertyFieldsSetUndo(
                this,
                [
                    ("ScrollSpeedX", oldScrollSpeedX),
                    ("ScrollSpeedY", oldScrollSpeedY),
                    ("ParamTable", oldParamTable)
                ],
                    $"{IconUtil.ICON_RUNNING} Updated DV Scroll Rate"
                ));
            }
        }

        public void UpdateMatrix(string layer, ref Matrix4x4 matrix)
        {
            if (LayerMatrices.ContainsKey(layer))
                matrix *= LayerMatrices[layer];
        }

        public void Calc(Vector3 camera_pos)
        {
            var locator_pos = DVLocator != null ? DVLocator.mTranslation : Vector3.Zero;
            float cameraBottomY = camera_pos.Y - 15.5f / 2;

            Vector2 scrollRate = new(1 - ScrollSpeedX, 1 - ScrollSpeedY);

            foreach (var layer in ParamTable.Layers.Keys)
            {
                Vector2 scroll_config = ParamTable.Layers[layer];
                Vector2 distance = new(camera_pos.X - 4 - locator_pos.X, cameraBottomY - locator_pos.Y);
                Vector2 follow = Vector2.One - scroll_config;

                LayerMatrices[layer] = Matrix4x4.CreateTranslation(
                    distance.X * follow.X * scrollRate.X,
                    distance.Y * follow.Y * scrollRate.Y,
                    0);
            }
        }
    }
}
