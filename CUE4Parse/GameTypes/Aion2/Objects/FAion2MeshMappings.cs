using System.Runtime.CompilerServices;
using CUE4Parse.FileProvider.Vfs;
using CUE4Parse.MappingsProvider;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.IO;

namespace CUE4Parse.GameTypes.Aion2.Objects;

internal sealed class FAion2MeshMappings
{
    private static readonly ConditionalWeakTable<IoGlobalData, FAion2MeshMappings> Cache = new();
    private readonly ConditionalWeakTable<Struct, Struct> _overrides = new();
    private readonly bool _hasBoneSocketTransform;

    private static readonly Struct BoneSocketTransform = new(null, "BoneSocketTransform", null, new()
    {
        [0] = new(0, "Name", new PropertyType("NameProperty"), 1),
        [1] = new(0, "Value", new PropertyType("StructProperty", "Transform"), 1)
    }, 2);

    private FAion2MeshMappings(IoGlobalData globalData)
    {
        // Use the game's script names to distinguish the new mesh layout from older builds using the same preset.
        _hasBoneSocketTransform = Array.Exists(globalData.GlobalNameMap, name => name.Name == "BoneSocketTransform");
    }

    public static Struct? Resolve(FAssetArchive Ar, string type, Struct? mapping)
    {
        if (Ar.Owner?.Provider is not IVfsFileProvider { GlobalData: { } globalData }) return mapping;

        var mappings = Cache.GetValue(globalData, static data => new FAion2MeshMappings(data));
        if (!mappings._hasBoneSocketTransform) return mapping;
        if (type == "BoneSocketTransform") return mapping ?? BoneSocketTransform;
        if (mapping == null) return null;

        return mappings._overrides.GetValue(mapping, CreateMapping);
    }

    private static Struct CreateMapping(Struct mapping)
    {
        // Two blend flags were inserted before Sockets. Keep inherited indices relative to the new count.
        if (mapping.Name == "StaticMesh" && mapping.PropertyCount == 27 &&
            mapping.Properties.TryGetValue(20, out var sockets) && sockets.Name == "Sockets" &&
            mapping.Properties.TryGetValue(26, out var navCollision) && navCollision.Name == "NavCollision")
        {
            var properties = new Dictionary<int, PropertyInfo>(29);
            foreach (var (index, property) in mapping.Properties)
                properties[index < 20 ? index : index + 2] = property;

            properties[20] = new PropertyInfo(0, "bScreenSpaceMeshBlendSource", new PropertyType("BoolProperty"), 1);
            properties[21] = new PropertyInfo(0, "bScreenSpaceMeshBlendTarget", new PropertyType("BoolProperty"), 1);
            return new Struct(mapping.Context, mapping.Name, mapping.SuperType, properties, 29);
        }

        if (mapping.Name == "SkeletalMesh" && mapping.PropertyCount == 34 &&
            mapping.Properties.TryGetValue(33, out var distance) && distance.Name == "OverlayMaterialMaxDrawDistance")
        {
            var properties = new Dictionary<int, PropertyInfo>(mapping.Properties)
            {
                [34] = new(0, "BoneSocketTransforms", new PropertyType("ArrayProperty",
                    innerType: new PropertyType("StructProperty", "BoneSocketTransform")), 1)
            };
            return new Struct(mapping.Context, mapping.Name, mapping.SuperType, properties, 35);
        }

        return mapping;
    }
}
