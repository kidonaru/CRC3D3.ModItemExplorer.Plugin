using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// モデル配置先の振り分けファサード。MTE(ModelHackManagerWrapper)連携と
    /// 自前配置(SelfModelPlacer)を束ね、既存UIからは単一の配置窓口に見せる。
    /// </summary>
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

        public void CreateModel(string label, string fileName, int group, string pluginName, bool visible)
        {
            if (pluginName == SelfModelPlacer.PluginName)
            {
                selfPlacer.CreateModel(fileName, group, visible);
                return;
            }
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

        /// <summary>
        /// 操作対象として選択中のモデルか。選択できるのは自前配置分だけなので
        /// MTE 配置分は常に false になる
        /// </summary>
        public bool IsSelected(StudioModelStatWrapper model)
        {
            return model != null && selfPlacer.selectedModel == model;
        }

        /// <summary>
        /// 操作対象として選択する。自前配置分以外は SelfModelPlacer 側で無視される
        /// </summary>
        public void SelectModel(StudioModelStatWrapper model)
        {
            selfPlacer.selectedModel = model;
        }

        /// <summary>
        /// 自前配置分を全て破棄する。MTE 側は MTE が自分で後始末するため触らない
        /// </summary>
        public void DeleteAllSelfModels()
        {
            selfPlacer.DeleteAll();
        }
    }
}
