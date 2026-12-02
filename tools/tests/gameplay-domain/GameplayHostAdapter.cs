// Only application identity is needed by the production development-ad safety check.
// No Unity platform symbols are defined here, so network advertising remains disabled.
namespace UnityEngine
{
    public static class Application { public static string identifier => "com.aevareth.gameplaychecks"; }
}
