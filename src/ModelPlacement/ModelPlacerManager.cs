using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class ModelPlacerManager
    {
        private static ModelPlacerManager _instance = null;
        public static ModelPlacerManager instance
            => _instance ?? (_instance = new ModelPlacerManager());

        private SelfModelPlacer selfPlacer => SelfModelPlacer.instance;

        public List<StudioModelStatWrapper> modelList
        {
            get
            {
                var list = new List<StudioModelStatWrapper>(selfPlacer.modelList);
                return list;
            }
        }

        public void CreateModel(string fileName, string filePath, int group, bool visible)
        {
            selfPlacer.CreateModel(fileName, filePath, group, visible);
        }

        /// <summary>失敗したら null</summary>
        public StudioModelStatWrapper CreateOfficialBgObject(string assetName, int group, bool visible)
        {
            return selfPlacer.CreateGameModel(assetName, group, visible);
        }

        public void DeleteModel(StudioModelStatWrapper model)
        {
            if (model == null)
            {
                return;
            }

            if (selfPlacer.Owns(model))
            {
                selfPlacer.DeleteModel(model);
                return;
            }
        }

        public bool IsSelected(StudioModelStatWrapper model)
        {
            return model != null && selfPlacer.selectedModel == model;
        }

        public void SelectModel(StudioModelStatWrapper model)
        {
            selfPlacer.selectedModel = model;
        }

        public void DeleteAllSelfModels()
        {
            selfPlacer.DeleteAll();
        }
    }
}
