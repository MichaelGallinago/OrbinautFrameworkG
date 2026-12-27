using Godot;

namespace Framework.Utilities;

public static class NodeLookup
{
    extension(Node parent)
    {
        public T? FindDirectChild<T>() where T : class
        {
            int count = parent.GetChildCount();
            for (var i = 0; i < count; i++)
                if (parent.GetChild(i) is T match)
                    return match;

            return null;
        }
    }
}
