using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using GameEntitySystem;
using XmlUtilities;
using Engine;
using Game;

namespace ZanJhat.Core
{
    public static class ModEntityHelper
    {
        public const string DefaultPackageName = "survivalcraft";

        private static readonly Dictionary<string, string> m_entityToModMap = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> m_guidToNameMap = new Dictionary<string, string>();

        private static bool m_isInitialized = false;

        // Quét .xdb theo đúng thứ tự nạp của ModsManager.ModList; chỉ ghi nhận chủ sở hữu đầu tiên định nghĩa template gốc
        // để tránh các mod chỉ mở rộng component (như ZC-Creature.xdb) ghi đè chủ sở hữu của Player/Creature vanilla.
        public static void InitializeEntitySources()
        {
            if (m_isInitialized) return;

            foreach (ModEntity mod in ModsManager.ModList)
            {
                string packageName = mod.modInfo?.PackageName ?? DefaultPackageName;

                mod.GetFiles(".xdb", (filename, stream) =>
                {
                    try
                    {
                        XElement root = XmlUtils.LoadXmlFromStream(stream, Encoding.UTF8, true);

                        foreach (XElement element in root.Descendants("EntityTemplate"))
                        {
                            string name = element.Attribute("Name")?.Value;
                            string guid = element.Attribute("Guid")?.Value;

                            if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(guid))
                            {
                                if (!m_guidToNameMap.ContainsKey(guid))
                                {
                                    m_guidToNameMap[guid] = name;
                                }
                            }
                            else if (string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(guid))
                            {
                                if (m_guidToNameMap.TryGetValue(guid, out string mappedName))
                                {
                                    name = mappedName;
                                }
                            }

                            if (!string.IsNullOrEmpty(name) && !m_entityToModMap.ContainsKey(name))
                            {
                                m_entityToModMap[name] = packageName;
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        Log.Error($"Failed to parse .xdb in {packageName}: {e.Message}");
                    }
                });
            }

            m_isInitialized = true;
        }

        public static ModEntity GetModEntity(Entity entity)
        {
            string templateName = entity?.ValuesDictionary?.DatabaseObject?.Name;
            if (string.IsNullOrEmpty(templateName))
                return null;

            return GetModEntity(templateName);
        }

        public static ModEntity GetModEntity(string templateName)
        {
            if (string.IsNullOrEmpty(templateName))
                return null;

            if (!m_isInitialized)
            {
                InitializeEntitySources();
            }

            if (m_entityToModMap.TryGetValue(templateName, out string modPackageName))
            {
                return ModsManager.ModList.FirstOrDefault(m => m.modInfo?.PackageName == modPackageName);
            }

            return null;
        }

        public static string GetPackageName(Entity entity)
        {
            if (entity == null)
                return null;

            string templateName = entity.ValuesDictionary?.DatabaseObject?.Name;
            return GetPackageName(templateName);
        }

        public static string GetPackageName(string templateName)
        {
            ModEntity modEntity = GetModEntity(templateName);

            string packageName = modEntity?.modInfo?.PackageName;

            return string.IsNullOrEmpty(packageName) ? DefaultPackageName : packageName;
        }

        public static ModEntity GetModEntity(Block block)
        {
            if (block == null)
                return null;

            return GetModEntity(block.GetType());
        }

        public static ModEntity GetModEntity(Type blockType)
        {
            if (blockType == null)
                return null;

            return ModsManager.ModList.FirstOrDefault(m => m.BlockTypes.Contains(blockType));
        }

        public static string GetPackageName(Block block)
        {
            if (block == null)
                return DefaultPackageName;

            return GetPackageName(block.GetType());
        }

        public static string GetPackageName(Type blockType)
        {
            if (blockType == null)
                return DefaultPackageName;

            ModEntity modEntity = GetModEntity(blockType);

            string packageName = modEntity?.modInfo?.PackageName;

            return string.IsNullOrEmpty(packageName) ? DefaultPackageName : packageName;
        }
    }
}
