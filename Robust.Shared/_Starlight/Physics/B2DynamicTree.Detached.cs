using Robust.Shared.Maths;

// ReSharper disable once CheckNamespace
namespace Robust.Shared.Physics;

public sealed partial class B2DynamicTree<T>
{

    private bool IsDetached(Proxy leaf)
        => leaf != _root && _nodes[leaf].Parent == Proxy.Free;

    private void DetachLeaf(Proxy leaf)
    {
        ref var node = ref _nodes[leaf];
        node.Aabb = default;
        node.Parent = Proxy.Free;
    }
}
