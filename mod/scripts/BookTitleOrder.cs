using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using XRL;
using XRL.Language;
using XRL.Rules;
using XRL.World.Parts;

namespace CavesOfKod {
  // SetContents에서 추첨한 제목 길이와 마침표 위치가 판본과 다음 월드 추첨에 영향을 준다.
  // 게임이 이어서 쓸 난수는 설치본 말뭉치로 진행하고 한글 제목만 같은 책 시드로 별도 생성한다.
  [HasGameBasedStaticCache]
  [HarmonyPatch(typeof(MarkovBook), nameof(MarkovBook.SetContents))]
  public static class BookTitleOrder {
    [GameBasedStaticCache(false)] static MarkovChainData source;
    [GameBasedStaticCache(false)] static bool unavailable;
    [ThreadStatic] internal static bool readingOriginal;

    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
      var original = AccessTools.Method(typeof(MarkovChain), nameof(MarkovChain.GenerateTitle));
      bool found = false;
      foreach (var instruction in instructions) {
        if (instruction.opcode == OpCodes.Call && original.Equals(instruction.operand)) {
          found = true;
          yield return new CodeInstruction(OpCodes.Ldarg_0);
          instruction.operand = AccessTools.Method(typeof(BookTitleOrder), nameof(Generate));
        }
        yield return instruction;
      }
      if (!found) UnityEngine.Debug.LogWarning("[BookTitleOrder] 제목 생성 호출을 찾지 못했습니다.");
    }

    public static string Generate(MarkovChainData data, MarkovBook book) {
      if (LanguageLoader.ActiveLanguage != "ko" || The.Game == null || unavailable ||
          !string.Equals(book.BookCorpus, "LibraryCorpus.json", StringComparison.OrdinalIgnoreCase))
        return MarkovChain.GenerateTitle(data);

      string title = null;
      Stat.PushState("CavesOfKod.BookTitle");
      try {
        if (source == null) {
          readingOriginal = true;
          try {
            var corpus = MarkovChainData.LoadFromFile(DataManager.FilePath("LibraryCorpus.json"));
            MarkovBook.PostprocessLoadedCorpus(corpus);
            source = corpus;
          } catch (Exception e) {
            unavailable = true;
            UnityEngine.Debug.LogWarning("[BookTitleOrder] " + e);
          } finally { readingOriginal = false; }
        }
        if (source != null) {
          Stat.ReseedFrom(book.BookSeed + Genkit.Hash.String("Title"));
          title = MarkovChain.GenerateTitle(data);
        }
      } finally { Stat.PopState(); }
      if (source == null) return MarkovChain.GenerateTitle(data);
      readingOriginal = true;
      try { MarkovChain.GenerateTitle(source); }
      finally { readingOriginal = false; }
      return title;
    }
  }
}
