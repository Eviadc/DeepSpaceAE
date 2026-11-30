using System;
using System.Collections.Generic;
using System.Linq;
namespace DeepSpaceAE.Core.Network;
public sealed class ComponentOffer
{
    public string Id { get; }
    public int Price { get; }
    public int FirstChance { get; }
    public int FirstQuantity { get; }
    public int BulkChance { get; }
    public int BulkMinimum { get; }
    public int BulkMaximum { get; }
    public ComponentOffer(string id,int price,int firstChance,int firstQuantity,int bulkChance,int bulkMinimum,int bulkMaximum)
    {
        Id="deepspaceae."+id;
        Price=price;
        FirstChance=firstChance;
        FirstQuantity=firstQuantity;
        BulkChance=bulkChance;
        BulkMinimum=bulkMinimum;
        BulkMaximum=bulkMaximum;
    }
}
public static class AcquisitionCatalog
{
    public const int EngineerCost=200;
    public const string ContactSlip="deepspaceae.steve_contact";
    public const string Wireless="deepspaceae.wireless_connector";
    public const long ContactNumber=6322; // Telephone keypad: ME + 2 + 2.
    // Place large footprints before small parts can fragment the counter.
    // Per visit: price, first chance (%), first quantity, bulk chance (%), bulk quantity range.
    public static IReadOnlyList<ComponentOffer> Offers { get; }=Array.AsReadOnly(new[]{
        new ComponentOffer("core",             600,  24, 1,  5, 2, 2),
        new ComponentOffer("item_interface",   300,  45, 1, 10, 2, 3),
        new ComponentOffer("disk_drive",       500,  35, 1,  9, 2, 2),
        new ComponentOffer("terminal",         250,  45, 1, 10, 2, 2),
        new ComponentOffer("wireless_connector",450, 45, 2,  8, 4, 4),
        new ComponentOffer("drawer",           160,  40, 1,  8, 2, 3),
        new ComponentOffer("fluid_drawer",     160,  35, 1,  8, 2, 3),
        new ComponentOffer("drawer_controller",350,  35, 1,  8, 2, 2),
        new ComponentOffer("wrench",            60,  45, 1,  8, 2, 2),
        new ComponentOffer("disk_large",       800, 100, 1, 15, 2, 2),
        new ComponentOffer("disk_small",       200, 100, 2, 25, 3, 4),
        new ComponentOffer("capacity_upgrade",  80, 100, 2, 25, 3, 5),
        new ComponentOffer("tag_upgrade",      100, 100, 1, 25, 2, 3),
        new ComponentOffer("formation_bus",    180,  40, 1, 10, 2, 3),
        new ComponentOffer("annihilation_bus", 180,  40, 1, 10, 2, 3),
        new ComponentOffer("item_storage_bus", 120,  60, 1, 18, 3, 4),
        new ComponentOffer("import_bus",       150,  45, 1, 12, 2, 3),
        new ComponentOffer("export_bus",       150,  45, 1, 12, 2, 3),
        new ComponentOffer("pipeline",          20, 100, 3, 25, 4, 6)});
    public static IReadOnlyList<string> Starter { get; }=Array.AsReadOnly(new[]{"deepspaceae.core"}
        .Concat(Enumerable.Repeat("deepspaceae.pipeline",8)).Concat(Enumerable.Repeat("deepspaceae.item_storage_bus",2))
        .Concat(new[]{"deepspaceae.terminal","deepspaceae.disk_drive","deepspaceae.disk_small","deepspaceae.disk_small","deepspaceae.wrench",
            "deepspaceae.wireless_connector","deepspaceae.wireless_connector"}).ToArray());
    public static IReadOnlyList<string> UpgradeGifts { get; }=Array.AsReadOnly(Starter.Append(ContactSlip).ToArray());
    public static int Price(string id)=>id=="deepspaceae.energy_receiver"?350:id=="deepspaceae.fluid_interface"?300:Offers.First(o=>o.Id==id).Price;
    public static IReadOnlyList<string> RollStock(Func<int,bool> chance,Func<int,int,int> inclusiveRange)
    {
        var stock=new List<string>();
        foreach(var offer in Offers)
            if(chance(offer.FirstChance)) stock.AddRange(Enumerable.Repeat(offer.Id,offer.FirstQuantity));

        foreach(var offer in Offers)
        {
            if(!chance(offer.BulkChance)) continue;
            int count=inclusiveRange(offer.BulkMinimum,offer.BulkMaximum);
            if(count<offer.BulkMinimum || count>offer.BulkMaximum)
                throw new InvalidOperationException("Stock RNG outside requested range.");
            stock.AddRange(Enumerable.Repeat(offer.Id,count));
        }
        return stock.AsReadOnly();
    }

    public static IReadOnlyList<string> PairWirelessStock(IEnumerable<string> stock)
    {
        // New orders already contain adjacent pairs. Older orders can have singles
        // anywhere: emit a pair at the second connector and discard a trailing orphan.
        var result=new List<string>();
        bool pending=false;
        foreach(var id in stock)
        {
            if(id!=Wireless) result.Add(id);
            else
            {
                if(pending) { result.Add(Wireless); result.Add(Wireless); }
                pending=!pending;
            }
        }
        return result.AsReadOnly();
    }
}
