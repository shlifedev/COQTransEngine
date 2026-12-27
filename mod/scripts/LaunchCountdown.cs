using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using XRL;
using XRL.Language;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Text;

namespace CavesOfKod {
  // 남은 9~1턴은 timer가 유일한 인수다. 원작의 EmitMessage는 이 정수를
  // 발신자로 해석해 메시지를 버린다. 발사대의 이 호출에서만 플레이어를 명시한다.
  [HarmonyPatch(typeof(ShevaStarshipControl), nameof(ShevaStarshipControl.CheckTimer))]
  static class LaunchCountdown {
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
      var emit = AccessTools.Method(typeof(ReplaceBuilder), nameof(ReplaceBuilder.EmitMessage),
        new[] { typeof(char), typeof(bool), typeof(bool), typeof(bool), typeof(GameObject), typeof(GameObject), typeof(string) });
      foreach (var op in instructions) {
        if (emit != null && (op.opcode == OpCodes.Callvirt || op.opcode == OpCodes.Call) && emit.Equals(op.operand)) {
          op.opcode = OpCodes.Call;
          op.operand = AccessTools.Method(typeof(LaunchCountdown), nameof(Notify));
        }
        yield return op;
      }
    }

    static string Notify(ReplaceBuilder message, char color, bool fromDialog, bool popup, bool alwaysVisible,
                         GameObject goodFor, GameObject badFor, string sound) {
      if (LanguageLoader.ActiveLanguage == "ko" && alwaysVisible && !fromDialog && !popup)
        return message.EmitMessage(The.Player, color, fromDialog, popup, alwaysVisible, goodFor, badFor, sound);
      return message.EmitMessage(color, fromDialog, popup, alwaysVisible, goodFor, badFor, sound);
    }
  }
}
