using Fushigi.Byml;
using Fushigi.util;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace Fushigi.param
{
    public class DVLayerParamTable
    {
        public Dictionary<string, Vector2> Layers = new Dictionary<string, Vector2>();

        public void LoadDefault()
        {
            SARC.SARC packSarc = RomFS.GetOrLoadBootUpPack();
            var file = packSarc.OpenFile("Layer/DVLayerParamTable/Default.game__actor__DVLayerParamTable.bgyml");
            Load(new MemoryStream(file));
        }

        public void Load(string name)
        {
            var prefix = "Work/Layer/DVLayerParamTable/";
            if (name.StartsWith(prefix))
                name = name.Split(prefix)[1];

            name = name.Split('.')[0];

            var file = FileUtil.FindContentPath(Path.Combine("Layer", "DVLayerParamTable", $"{name}.game__actor__DVLayerParamTable.bgyml"));

            var pack = RomFS.GetOrLoadBootUpPack().OpenFile($"Layer/DVLayerParamTable/{name}.game__actor__DVLayerParamTable.bgyml");

            if (File.Exists(file))
                Load(new MemoryStream(File.ReadAllBytes(file)));
            else if (pack != null)
                Load(new MemoryStream(pack));
            else
                LoadDefault();
        }

        public void Load(MemoryStream stream)
        {
            var root = (BymlHashTable)new Byml.Byml(stream).Root;
            var list = (BymlHashTable)root["LayerParams"];

            Layers.Clear();
            foreach (var layer in list.Pairs)
            {
                var v = (BymlHashTable)layer.Value;

                float x = v.ContainsKey("X") ? BymlUtil.GetNodeData<float>(v["X"]) : 0f;
                float y = v.ContainsKey("Y") ? BymlUtil.GetNodeData<float>(v["Y"]) : 0f;

                Layers.Add(layer.Name, new Vector2(x, y));
            }
            //Layers["DvScreen"] = new Vector2(1, 1);
        }
    }
}
