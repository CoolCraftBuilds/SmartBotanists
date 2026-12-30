using System;
using System.Collections.Generic;
using Il2CppScheduleOne.Core.Items.Framework;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Management;
using Il2CppScheduleOne.ObjectScripts;

namespace SmartBotanist
{
    /// <summary>Finding and naming things, the same way every time.</summary>
    internal static class World
    {
        public static string ItemId(ItemInstance? item)
        {
            try { return item == null ? "<none>" : (item.Cast<BaseItemInstance>().ID ?? "<null-id>"); }
            catch (Exception e) { return $"<err:{e.GetType().Name}>"; }
        }

        public static string Describe(ItemInstance? item)
        {
            if (item == null) return "<none>";
            try { return $"{ItemId(item)}x{item.Cast<BaseItemInstance>().Quantity}"; }
            catch { return ItemId(item); }
        }

        /// <summary>Names are not unique -- four racks all say "Storage Rack" until someone
        /// renames them -- so the GUID tail goes on every label.</summary>
        public static string Tag(Il2CppSystem.Guid guid)
        {
            var s = guid.ToString();
            return s.Length >= 8 ? s.Substring(0, 8) : s;
        }

        public static string Describe(ITransitEntity? e)
        {
            if (e == null) return "<null>";
            try { return $"{e.Name}#{Tag(e.GUID)}"; }
            catch (Exception ex) { return $"<err:{ex.GetType().Name}>"; }
        }

        public static string Key(ITransitEntity? e)
        {
            try { return e == null ? "?" : e.GUID.ToString(); }
            catch { return "?"; }
        }

        public static string Name(Botanist botanist) => Safe(() => $"{botanist.FirstName} {botanist.LastName}".Trim());

        public static string Safe(Func<string> f)
        {
            try { return f() ?? ""; }
            catch { return ""; }
        }
    }
}
