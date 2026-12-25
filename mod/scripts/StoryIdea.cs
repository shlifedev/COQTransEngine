using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace CavesOfKod {
/// 역사·마을 조각을 ⟦종류|값⟧ '뜻'으로 담아 자리에 맞게 활용한다.
public static class StoryIdea {
  static readonly string[] Roles = {
    "이름", "계기", "가르침", "삶", "까닭", "청유", "은총", "저주처",
    "행실", "금지", "명령", "우려", "동참", "이유", "지지"
  };

  // 종류별 쓰임 틀. 내부 조사는 Josa()가 받침에 맞춰 바로 푼다.
  static readonly Dictionary<string, string[]> Ideas = new Dictionary<string, string[]> {
    ["땅찾기"] = new[] { "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아주는 일", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아주다가", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아주자는", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아주며", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아준다는 이유로", "{0}을(를) 사랑하는 이들을 위해 {1}을(를) 찾자", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아주는 한", "{0}을(를) 사랑하는 이들을 위해 {1}을(를) 찾는 자들에게", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아주게 된다", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아주지 마라", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아주라", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아주기라도 하면", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아준다면", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아주는 게", "{0}을(를) 사랑하는 이들에게 {1}을(를) 찾아주는 이들" },
    ["땅반대"] = new[] { "{1}에도 {0}에도 맞서는 자들", "{1}과(와) {0}에 모두 맞서는 자들을 보고", "{1}에도 {0}에도 맞서는 이들을 받들자는", "{1}에도 {0}에도 맞서는 이들을 섬기며", "{1}에도 {0}에도 맞서는 이들 때문에", "{1}에도 {0}에도 맞서는 이들을 받들자", "{1}에도 {0}에도 맞서는 이들이 보살피는 한", "{1}에도 {0}에도 맞서는 자들에게", "{1}에도 {0}에도 맞서는 자들을 따르게 된다", "{1}에도 {0}에도 맞서는 자들을 섬기지 마라", "{1}에도 {0}에도 맞서는 자들을 섬기라", "{1}에도 {0}에도 맞서는 자들을 따르기라도 하면", "{1}에도 {0}에도 맞서는 이들을 따른다면", "{1}에도 {0}에도 맞서는 자들을 따르는 게", "{1}에도 {0}에도 맞서는 이들" },
    ["박해탈출"] = new[] { "{0}을(를) 사랑한 죄로 받던 박해에서 벗어나는 일", "{0}을(를) 사랑한 죄로 박해를 받다 벗어나면서", "{0}을(를) 사랑한 죄로 받는 박해에서 벗어나자는", "{0}을(를) 사랑한 죄로 받던 박해에서 벗어나", "{0}을(를) 사랑한 죄로 박해를 피해 왔다는 이유로", "{0}을(를) 사랑한 죄로 받는 박해에서 벗어나자", "{0}을(를) 사랑해도 박해받지 않는 한", "{0}을(를) 사랑한 죄로 받던 박해를 피해 달아난 자들에게", "{0}을(를) 사랑한 죄로 받던 박해에서 벗어나게 된다", "{0}을(를) 사랑한 죄로 받던 박해에서 벗어나지 마라", "{0}을(를) 사랑한 죄로 받던 박해에서 벗어나라", "{0}을(를) 사랑한 죄로 받던 박해를 피하기라도 하면", "{0}을(를) 사랑한 죄로 받던 박해에서 벗어난다면", "{0}을(를) 사랑한 죄로 받던 박해를 피하는 게", "{0}을(를) 사랑한 죄로 박해받다 벗어난 이들" },
    ["박해자"] = new[] { "{0}을(를) 사랑하는 이들을 박해한 자들", "{0}을(를) 사랑하는 이들을 박해한 자들을 보고", "{0}을(를) 사랑하는 이들을 박해한 자들을 섬기자는", "{0}을(를) 사랑하는 이들을 박해한 자들을 섬기며", "{0}을(를) 사랑하는 이들을 박해한 자들 때문에", "{0}을(를) 사랑하는 이들을 박해한 자들을 받들자", "{0}을(를) 사랑하는 이들을 박해한 자들이 보살피는 한", "{0}을(를) 사랑하는 이들을 박해한 자들에게", "{0}을(를) 사랑하는 이들을 박해한 자들을 따르게 된다", "{0}을(를) 사랑하는 이들을 박해한 자들을 섬기지 마라", "{0}을(를) 사랑하는 이들을 박해한 자들을 섬기라", "{0}을(를) 사랑하는 이들을 박해한 자들을 섬기기라도 하면", "{0}을(를) 사랑하는 이들을 박해한 자들을 섬긴다면", "{0}을(를) 사랑하는 이들을 박해한 자들을 섬기는 게", "{0}을(를) 사랑하는 이들을 박해한 자들" },
    ["묵상"] = new[] { "{0}을(를) 묵상하는 일", "{0}을(를) 묵상하다가", "{0}을(를) 묵상하자는", "{0}을(를) 묵상하며", "{0}을(를) 묵상한다는 이유로", "{0}을(를) 묵상하자", "{0}을(를) 묵상하는 한", "{0}을(를) 묵상하는 자들에게", "{0}을(를) 묵상하게 된다", "{0}을(를) 묵상하지 마라", "{0}을(를) 묵상하라", "{0}을(를) 묵상하기라도 하면", "{0}을(를) 묵상한다면", "{0}을(를) 묵상하는 게", "{0}을(를) 묵상하는 이들" },
    ["모독"] = new[] { "{0}을(를) 모독하는 일", "{0}을(를) 모독하다가", "{0}을(를) 모독하자는", "{0}을(를) 모독하며", "{0}을(를) 모독한다는 이유로", "{0}을(를) 모독하자", "{0}을(를) 모독하는 한", "{0}을(를) 모독하는 자들에게", "{0}을(를) 모독하게 된다", "{0}을(를) 모독하지 마라", "{0}을(를) 모독하라", "{0}을(를) 모독하기라도 하면", "{0}을(를) 모독한다면", "{0}을(를) 모독하는 게", "{0}을(를) 모독하는 자들" },
    ["수호"] = new[] { "{0}을(를) 지키는 일", "{0}을(를) 지키다가", "{0}을(를) 지키자는", "{0}을(를) 지키며", "{0}을(를) 지킨다는 이유로", "{0}을(를) 지키자", "{0}을(를) 지키는 한", "{0}을(를) 지키는 자들에게", "{0}을(를) 지키게 된다", "{0}을(를) 지키지 마라", "{0}을(를) 지키라", "{0}을(를) 지키기라도 하면", "{0}을(를) 지킨다면", "{0}을(를) 지키는 게", "{0}을(를) 지키는 이들" },
    ["공격"] = new[] { "{0}을(를) 공격하는 일", "{0}을(를) 공격하다가", "{0}을(를) 공격하자는", "{0}을(를) 공격하며", "{0}을(를) 공격한다는 이유로", "{0}을(를) 공격하자", "{0}을(를) 공격하는 한", "{0}을(를) 공격하는 자들에게", "{0}을(를) 공격하게 된다", "{0}을(를) 공격하지 마라", "{0}을(를) 공격하라", "{0}을(를) 공격하기라도 하면", "{0}을(를) 공격한다면", "{0}을(를) 공격하는 게", "{0}을(를) 공격하는 자들" },
    ["자리찾기"] = new[] { "{자리} 자리를 찾는 일", "{자리} 자리를 찾다가", "{자리} 자리를 찾자는", "{자리} 자리를 찾으며", "{자리} 자리를 찾는다는 이유로", "{자리} 자리를 찾자", "{자리} 자리를 찾는 한", "{자리} 자리를 찾는 자들에게", "{자리} 자리를 찾게 된다", "{자리} 자리를 찾지 마라", "{자리} 자리를 찾으라", "{자리} 자리를 찾기라도 하면", "{자리} 자리를 찾는다면", "{자리} 자리를 찾는 게", "{자리} 자리를 찾는 이들" },
    ["행동혐오"] = new[] { "{0}을(를) 미워하는 마음", "{0}을(를) 미워하다가", "{0}을(를) 미워하자는", "{0}을(를) 미워하며", "{0}을(를) 미워한다는 이유로", "{0}을(를) 미워하자", "{0}을(를) 미워하는 한", "{0}을(를) 미워하는 자들에게", "{0}을(를) 미워하게 된다", "{0}을(를) 미워하지 마라", "{0}을(를) 미워하라", "{0}을(를) 미워하기라도 하면", "{0}을(를) 미워한다면", "{0}을(를) 미워하는 게", "{0}을(를) 미워하는 이들" },
    ["전도"] = new[] { "{0}의 복음을 전하는 일", "{0}의 복음을 전하다가", "{0}의 복음을 전하자는", "{0}의 복음을 전하며", "{0}의 복음을 전한다는 이유로", "{0}의 복음을 전하자", "{0}의 복음을 전하는 한", "{0}의 복음을 전하는 자들에게", "{0}의 복음을 전하게 된다", "{0}의 복음을 전하지 마라", "{0}의 복음을 전하라", "{0}의 복음을 퍼뜨리기라도 하면", "{0}의 복음을 전한다면", "{0}의 복음을 전하는 게", "{0}의 복음을 퍼뜨리는 이들" },
    ["모독자"] = new[] { "{0}을(를) 모독하는 자들", "{0}을(를) 모독하는 자들을 보고", "{0}을(를) 모독하는 자들을 받들자는", "{0}을(를) 모독하는 자들을 섬기며", "{0}을(를) 모독하는 자들 때문에", "{0}을(를) 모독하는 자들을 받들자", "{0}을(를) 모독하는 자들이 보살피는 한", "{0}을(를) 모독하는 자들에게", "{0}을(를) 모독하는 자들을 따르게 된다", "{0}을(를) 모독하는 자들을 섬기지 마라", "{0}을(를) 모독하는 자들을 섬기라", "{0}을(를) 모독하는 자들을 따르기라도 하면", "{0}을(를) 모독하는 자들을 따른다면", "{0}을(를) 모독하는 자들을 따르는 게", "{0}을(를) 모독하는 자들" },
    ["불경"] = new[] { "{0}을(를) 향한 {1}", "{0}을(를) 향한 {1}을(를) 보고", "{0}을(를) 향한 {1}을(를) 받들자는", "{0}을(를) 향한 {1}을(를) 받들며", "{0}을(를) 향한 {1} 때문에", "{0}을(를) 향한 {1}을(를) 받들자", "{0}을(를) 향한 {1}이(가) 이어지는 한", "{0} 앞에서 {1}을(를) 일삼는 자들에게", "{0} 앞에서 {1}을(를) 일삼게 된다", "{0} 앞에서 {1}을(를) 일삼지 마라", "{0} 앞에서 {1}을(를) 일삼으라", "{0} 앞에서 {1}을(를) 일삼기라도 하면", "{0} 앞에서 {1}을(를) 일삼는다면", "{0} 앞에서 {1}을(를) 일삼는 게", "{0} 앞에서 {1}을(를) 일삼는 이들" },
    ["해치는자"] = new[] { "{0}을(를) {1} 자들", "{0}을(를) {1} 자들을 보고", "{0}을(를) {1} 자들을 받들자는", "{0}을(를) {1} 자들을 섬기며", "{0}을(를) {1} 자들 때문에", "{0}을(를) {1} 자들을 받들자", "{0}을(를) {1} 자들이 보살피는 한", "{0}을(를) {1} 자들에게", "{0}을(를) {1} 자들을 따르게 된다", "{0}을(를) {1} 자들을 섬기지 마라", "{0}을(를) {1} 자들을 섬기라", "{0}을(를) {1} 자들을 돕기라도 하면", "{0}을(를) {1} 자들을 돕는다면", "{0}을(를) {1} 자들을 돕는 게", "{0}을(를) {1} 자들" },
    ["기예"] = new[] { "{기예}", "{법}을(를) 익히다가", "{법}을(를) 익히자는", "{법}을(를) 익히며", "{법}을(를) 익힌다는 이유로", "{법}을(를) 익히자", "{법}을(를) 익히는 한", "{법}을(를) 익히는 자들에게", "{법}을(를) 익히게 된다", "{법}을(를) 익히지 마라", "{법}을(를) 익히라", "{법}을(를) 익히기라도 하면", "{법}을(를) 익힌다면", "{법}을(를) 익히는 게", "{법}을(를) 익히는 이들" },
    ["오용"] = new[] { "{법}을(를) {1}하는 일", "{법}을(를) {1}하다가", "{법}을(를) {1}하자는", "{법}을(를) {1}하며", "{법}을(를) {1}한다는 이유로", "{법}을(를) {1}하자", "{법}을(를) {1}하는 한", "{법}을(를) {1}하는 자들에게", "{법}을(를) {1}하게 된다", "{법}을(를) {1}하지 마라", "{법}을(를) {1}하라", "{법}을(를) {1}하기라도 하면", "{법}을(를) {1}한다면", "{법}을(를) {1}하는 게", "{법}을(를) {1}하는 자들" },
    ["요리"] = new[] { "이름난 요리 {0}", "이름난 요리 {0}을(를) 보고", "이름난 요리 {0}을(를) 기리자는", "이름난 요리 {0}을(를) 기리며", "이름난 요리 {0} 때문에", "이름난 요리 {0}을(를) 기리자", "이름난 요리 {0}의 은혜가 이어지는 한", "이름난 요리 {0} 위에", "이름난 요리 {0}을(를) 즐기게 된다", "이름난 요리 {0}을(를) 즐기지 마라", "이름난 요리 {0}을(를) 즐기라", "이름난 요리 {0}을(를) 받들기라도 하면", "이름난 요리 {0}을(를) 아낀다면", "이름난 요리 {0}을(를) 기리는 게", "이름난 요리 {0}을(를) 기리는 이들" },
    ["행동"] = new[] { "{명사}", "{다가}", "{가르침}", "{며}", "{까닭}", "{청유}", "{관형} 한", "{관형} 자들에게", "{결과}", "{금지}", "{명령}", "{기}라도 하면", "{면}", "{관형} 게", "{관형} 이들" },
    ["사람"] = new[] { "{0}", "{0}을(를) 보고", "{0}을(를) 받들자는", "{0}을(를) 섬기며", "{0} 때문에", "{0}을(를) 받들자", "{0}이(가) 우리를 보살피는 한", "{0}에게", "{0}을(를) 따르게 된다", "{0}을(를) 섬기지 마라", "{0}을(를) 섬기라", "{0}을(를) 섬기기라도 하면", "{0}을(를) 섬긴다면", "{0}을(를) 섬기는 게", "{0}" },
    ["집단"] = new[] { "{0}", "{0}을(를) 보고", "{0}을(를) 받들자는", "{0}을(를) 받들며", "{0} 때문에", "{0}을(를) 받들자", "{0}이(가) 우리를 보살피는 한", "{0}에게", "{0}을(를) 따르게 된다", "{0}을(를) 섬기지 마라", "{0}을(를) 섬기라", "{0}을(를) 따르기라도 하면", "{0}을(를) 따른다면", "{0}을(를) 따르는 게", "{0}" },
    ["사물"] = new[] { "{0}", "{0}을(를) 보고", "{0}을(를) 기리자는", "{0}을(를) 소중히 여기며", "{0} 때문에", "{0}을(를) 기리자", "{0}의 은혜가 이어지는 한", "{0} 위에", "{0}을(를) 받들게 된다", "{0}을(를) 받들지 마라", "{0}을(를) 받들라", "{0}을(를) 받들기라도 하면", "{0}을(를) 소중히 여긴다면", "{0}을(를) 받드는 게", "{0}을(를) 받드는 이들" },
    ["개념"] = new[] { "{0}", "{0}을(를) 생각하다가", "{0}을(를) 받들자는", "{0}을(를) 받들며", "{0} 때문에", "{0}을(를) 받들자", "{0}의 가르침을 따르는 한", "{0}을(를) 받드는 자들에게", "{0}을(를) 받들게 된다", "{0}을(를) 받들지 마라", "{0}을(를) 받들라", "{0}을(를) 숭배하기라도 하면", "{0}을(를) 소중히 여긴다면", "{0}을(를) 받드는 게", "{0}을(를) 받드는 이들" }
  };

  // TextFragments·성질 낱말 사전: 낱말\t종류\t이름·어간[\t사람이다\t사람어떤지\t사람관형]
  const string WordRows =
@"가축	사물	가축
강	사물	강
거룩함	개념	거룩함	거룩하다	거룩한지	거룩한
걷기	행동	걷
경축하기	행동	경축하
고요한 풀밭	사물	고요한 풀밭
고요히 일렁이기	행동	고요히 일렁이
굴	사물	굴
굴 파기	행동	굴을 파
굽은 면 떠돌기	행동	굽은 면을 떠돌
그늘 쬐기	행동	그늘에서 쉬
그늘에서 낮잠 자기	행동	그늘에서 낮잠 자
그늘진 구석	사물	그늘진 구석
그래프 이론	개념	그래프 이론
그림	사물	그림
긋기	행동	긋
기계 생명	사물	기계 생명
기도	행동	기도하
기리기	행동	기리
기어다니기	행동	기어다니
기이한 유물 찾기	행동	기이한 유물을 찾
길 잃은 벌레 기다리기	행동	길 잃은 벌레를 기다리
까다롭게 둥지 틀기	행동	깐깐하게 둥지를 틀
까닭 없이 종종거리기	행동	까닭 없이 종종거리
깨달음	개념	깨달음	깨달은 바가 크다	깨달은 바가 큰지	깨달은 바가 큰
껍데기 속에 들어앉기	행동	껍데기 속에 들어앉
껍데기 속에서 잠자기	행동	껍데기 속에서 잠자
꿀	사물	꿀
나무라는 듯한 침묵	개념	나무라는 듯한 침묵
남이 일군 땅	사물	남이 일군 땅
낮잠	개념	낮잠
넉넉한 먹이	사물	넉넉한 먹이
넉넉한 햇빛	사물	넉넉한 햇빛
녹았다 굳었다 하기	행동	녹았다 굳었다 하
높은 가지	사물	높은 가지
다름	개념	다름
다섯눈꼴 무늬	사물	다섯눈꼴 무늬
단식	행동	단식하
단조로운 맥박 신호 내보내기	행동	단조로운 맥박 신호를 내보내
달 보고 울부짖기	행동	달을 보고 울부짖
대지의 곡식	사물	대지의 곡식
대지의 소출	사물	대지의 소출
더러움	개념	더러움	더럽다	더러운지	더러운
덕	개념	덕	덕스럽다	덕스러운지	덕스러운
도예	개념	도예
돌씨 과일	사물	돌씨 과일
돕기	행동	돕
동료와 지루한 대화 나누기	행동	동료와 지루한 대화를 나누
동무에게 지저귀기	행동	동무에게 지저귀
둥지 틀 땅	사물	둥지 틀 땅
둥지 틀기	행동	둥지를 틀
드높이기	행동	드높이
드러눕기	행동	드러눕
듣기	행동	듣
등딱지	사물	등딱지
따뜻한 끼니	사물	따뜻한 끼니
따뜻한 바위	사물	따뜻한 바위
따뜻한 바위에 드러눕기	행동	따뜻한 바위에 드러눕
딱정벌레달 보고 울부짖기	행동	딱정벌레달을 보고 울부짖
딱정벌레달 빛 아래 울기	행동	딱정벌레달 빛 아래 울
딱정벌레달 아래 개굴거리기	행동	딱정벌레달 아래 개굴거리
딱정벌레달 아래 쉭쉭거리기	행동	딱정벌레달 아래 쉭쉭거리
땅속에 굴 뚫기	행동	땅속에 굴을 뚫
땅에 굴 파기	행동	땅에 굴을 파
땅에 뿌리 내리기	행동	땅에 뿌리를 내리
떼 지어 불어나기	행동	떼 지어 불어나
똥 뒤지기	행동	똥을 뒤지
라 길들이기	행동	라를 길들이
레셰프	사람	레셰프
마을 약탈하기	행동	마을을 약탈하
막	사물	막
만들기	행동	만들
말과 노래의 재주	개념	말과 노래의 재주
먹이 뒤지기	행동	먹이를 뒤지
모르기	행동	모르
목청껏 새소리 내기	행동	목청껏 새소리를 내
무례	개념	무례	무례하다	무례한지	무례한
무르익은 시체	사물	무르익은 시체
무방비한 마을	사물	무방비한 마을
무사 까먹기	행동	무사를 까먹
무엇이든 때려죽이기	행동	무엇이든 때려죽이
무정부	개념	무정부
묵상	행동	묵상하
묵상하기	행동	묵상하
물	사물	물
물건과 교감하기	행동	물건과 교감하
물말 뜯어 먹기	행동	물말을 뜯어 먹
물웅덩이	사물	물웅덩이
물의 필연	개념	물의 필연
물질 되빨아들이기	행동	물질을 되빨아들이
민주주의	개념	민주주의
바람에 흔들리기	행동	바람에 흔들리
박자 맞춰 출렁이기	행동	박자에 맞춰 출렁이
버린 뼈에서 살 발라 먹기	행동	버린 뼈에서 살을 발라 먹
벌레	사물	벌레
벌레 삼키기	행동	벌레를 삼키
벌레 유충	사물	벌레 유충
벌레에게 몸 내주기	행동	벌레에게 몸을 내주
벌집 지을 땅	사물	벌집 지을 땅
벌집을 위해 붕붕거리기	행동	벌집을 위해 붕붕거리
별빛 아래 짐승 고기 뜯기	행동	별빛 아래 짐승 고기를 뜯
분별	개념	분별	분별이 있다	분별이 있는지	분별이 있는
불경	개념	불경	불경하다	불경한지	불경한
불경함	개념	불경함	불경하다	불경한지	불경한
불신앙	개념	불신앙	믿음이 없다	믿음이 없는지	믿음이 없는
불운한 농부	사물	불운한 농부
비행의 은총	개념	비행의 은총
빈둥거리기	행동	빈둥거리
빙빙 돌며 헤엄치기	행동	빙빙 돌며 헤엄치
빛물고기에게 포효하기	행동	빛물고기에게 포효하
빵과 포도주	사물	빵과 포도주
뼈에서 살 발라 먹기	행동	뼈에서 살을 발라 먹
뿌리 내리기	행동	뿌리를 내리
뿔로 온갖 것 들이받기	행동	뿔로 온갖 것을 들이받
사냥과 채집	행동	사냥하고 채집하
사냥과 채집하기	행동	사냥하고 채집하
사랑	개념	사랑	사랑이 깊다	사랑이 깊은지	사랑이 깊은
새소리로 노래하기	행동	새소리로 노래하
생각에 잠긴 자세로 앉아 있기	행동	생각에 잠긴 자세로 앉아 있
선함	개념	선함	선하다	선한지	선한
소금 사구 떠돌기	행동	소금 사구를 떠돌
소금 태양	사물	소금 태양
소금 태양을 가리는 그늘	사물	소금 태양을 가리는 그늘
소금 흩날리는 하늘	사물	소금 흩날리는 하늘
속내 감추기	행동	속내를 감추
수백 년 뒤집힌 비트에서 의미를 다시 짜 맞추기	행동	수백 년 뒤집힌 비트에서 의미를 다시 짜 맞추
순수함	개념	순수함	순수하다	순수한지	순수한
술	사물	술
시	개념	시
신성 모독	개념	신성 모독	신성을 모독한다	신성을 모독하는지	신성을 모독하는
신성함	개념	신성함	신성하다	신성한지	신성한
신중함	개념	신중함	신중하다	신중한지	신중한
썩어 가는 생물량	사물	썩어 가는 생물량
쓰기	행동	쓰
안전이 주는 평온	개념	안전이 주는 평온
알 낳고 딱딱거리기	행동	알 낳고 딱딱거리
알 낳기	행동	알을 낳
애벌레	사물	애벌레
애벌레 품기	행동	애벌레를 품
액체 웅덩이	사물	액체 웅덩이
에워싸인 안전	개념	에워싸인 안전
여왕	사람	여왕
연못	사물	연못
열매와 잔가지	사물	열매와 잔가지
예술	개념	예술
오르기	행동	오르
오부작	사물	오부작
온갖 빛깔의 초록	사물	온갖 빛깔의 초록
온기	개념	온기
온종일 자다가 새 쫓기	행동	온종일 자다가 새를 쫓
왕	사람	왕
외골격의 보호	개념	외골격의 보호
외설	개념	외설	외설스럽다	외설스러운지	외설스러운
외톨이	사람	외톨이
우러르기	행동	우러르
우리 밭 돌보기	행동	우리 밭을 돌보
우리 스튜 곁에서 일렁이기	행동	우리 스튜 곁에서 일렁이
우리 스튜로 벌레 스튜 만들기	행동	우리 스튜로 벌레 스튜를 만들
우리 스튜를 벌레 스튜로 만들기	행동	우리 스튜를 벌레 스튜로 만들
우리 스튜에서 목욕하기	행동	우리 스튜에서 목욕하
우리 음식 먹기	행동	우리 음식을 먹
우리 집 담벼락 다지기	행동	우리 집 담벼락을 다지
우리 집에 거미줄 치기	행동	우리 집에 거미줄을 치
우리 집에서 잠자기	행동	우리 집에서 잠을 자
우리 짠물풀에 파묻히기	행동	우리 짠물풀에 파묻히
우리 침낭에서 자고 우리 의자에 앉기	행동	우리 침낭에서 자고 우리 의자에 앉
우리 화롯가에서 겨울잠 자기	행동	우리 화롯가에서 겨울잠을 자
우리에게 지저귀기	행동	우리에게 지저귀
위계	개념	위계
위계의 철폐	개념	위계의 철폐
유체 역학	개념	유체 역학
유혹하듯 입 벌리고 앉아 있기	행동	유혹하듯 입을 벌리고 앉아 있
육각류	집단	육각류
으르렁거리기	행동	으르렁거리
이산화탄소	사물	이산화탄소
이종 포식	개념	이종 포식
일굴 땅	사물	일굴 땅
일렁이기	행동	일렁이
잇기	행동	잇
자동인형	집단	자동인형
잔혹함	개념	잔혹함	잔혹하다	잔혹한지	잔혹한
재잘거림	개념	재잘거림
점액	사물	점액
정다면체	사물	정다면체
젤라틴	사물	젤라틴
주민들	집단	주민들
주머니 차원	사물	주머니 차원
주인 없는 물질	사물	주인 없는 물질
지느러미	사물	지느러미
지식	개념	지식	아는 것이 많다	아는 것이 많은지	아는 것이 많은
지혜	개념	지혜	지혜롭다	지혜로운지	지혜로운
집	사물	집
집게질의 기예	개념	집게질의 기예
짓기	행동	짓
짝짓기	행동	짝짓기하
짠물풀에 파묻히기	행동	짠물풀에 파묻히
찬미하기	행동	찬미하
찬양하기	행동	찬양하
채소	사물	채소
책 읽기	행동	책을 읽
천문학자	사람	천문학자
천박함	개념	천박함	천박하다	천박한지	천박한
천천히 걷기	행동	천천히 걷
철학	개념	철학
철학자	사람	철학자
추악함	개념	추악함	추악하다	추악한지	추악한
축성하기	행동	축성하
축축한 곳	사물	축축한 곳
칭송하기	행동	칭송하
카사페센스	사물	카사페센스
키틴	사물	키틴
태양	사물	태양
터벅터벅 걷기	행동	터벅터벅 걷
텅 빈 곳의 성소	사물	텅 빈 곳의 성소
팔도 다리도 머리도 없는 몸	사물	팔다리도 머리도 없는 몸
팔도 다리도 없는 몸	사물	팔다리 없는 몸
평온과 고요	개념	평온과 고요
풀밭	사물	풀밭
하릴없이 어슬렁거리기	행동	하릴없이 어슬렁거리
한가로이 거닐기	행동	한가로이 거닐
한곳에 눌러사는 것들의 집	사물	한곳에 눌러사는 것들의 집
한낮의 소금 태양 아래 낮잠 자기	행동	한낮의 소금 태양 아래 낮잠 자
햇볕 쬐기	행동	햇볕을 쬐
호수	사물	호수
흙에서 물 마시기	행동	흙에서 물을 마시";

  // 사물·행동 대상 성질 서술 (이다, 어떤지)
  static readonly Dictionary<string, string[]> ThingTraits = new Dictionary<string, string[]> {
    ["지혜"] = new[] { "지혜를 준다", "큰 지혜를 주는지" },
    ["신중함"] = new[] { "신중함을 일깨운다", "신중하게 만드는지" },
    ["분별"] = new[] { "분별을 가르친다", "분별을 길러 주는지" },
    ["사랑"] = new[] { "사랑을 불러일으킨다", "큰 사랑을 불러일으키는지" },
    ["신성함"] = new[] { "신성하다", "신성한지" },
    ["거룩함"] = new[] { "거룩하다", "거룩한지" },
    ["불경함"] = new[] { "불경하다", "불경한지" },
    ["불경"] = new[] { "불경하다", "불경한지" },
    ["잔혹함"] = new[] { "잔혹하다", "잔혹한지" },
    ["신성 모독"] = new[] { "신성을 모독한다", "신성을 모독하는지" },
    ["더러움"] = new[] { "더럽다", "더러운지" },
    ["추악함"] = new[] { "추악하다", "추악한지" },
    ["천박함"] = new[] { "천박하다", "천박한지" },
    ["순수함"] = new[] { "순수하다", "순수한지" },
    ["선함"] = new[] { "선하다", "선한지" },
    ["지식"] = new[] { "깊은 앎을 준다", "깊은 앎을 주는지" },
    ["깨달음"] = new[] { "큰 깨달음을 준다", "큰 깨달음을 주는지" },
    ["덕"] = new[] { "덕을 일깨운다", "덕을 일깨우는지" },
    ["외설"] = new[] { "외설스럽다", "외설스러운지" },
    ["불신앙"] = new[] { "믿음을 흔든다", "믿음을 뒤흔드는지" },
    ["무례"] = new[] { "무례하다", "무례한지" }
  };

  static readonly Dictionary<string, string[]> Words = BuildWords();
  static Dictionary<string, string[]> BuildWords() {
    var d = new Dictionary<string, string[]>();
    foreach (var raw in WordRows.Split('\n')) {
      var line = raw.TrimEnd('\r');
      if (line.Length == 0) continue;
      var p = line.Split('\t');
      if (p.Length >= 3) d[p[0]] = p;
    }
    return d;
  }

  /// 끝 글자 받침 (0 없음, 8 ㄹ). 색 표시·괄호·부호는 건너뛴다.
  public static int Final(string s, int end = -1) {
    if (string.IsNullOrEmpty(s)) return 0;
    if (end < 0 || end > s.Length) end = s.Length;
    for (int i = end - 1; i >= 0; i--) {
      char c = s[i];
      if (i > 0 && s[i - 1] == '&' || i > 0 && s[i - 1] == '^') { i--; continue; }
      if (c == '}' && i > 0 && s[i - 1] == '}') { i--; continue; }
      if (c == ']' || c == ')') {
        char open = c == ']' ? '[' : '(';
        int j = i;
        while (j > 0 && s[j] != open) j--;
        if (j > 0) i = j;
        continue;
      }
      if (c >= '가' && c <= '힣') return (c - '가') % 28;
      if (c >= '0' && c <= '9') return c == '1' || c == '7' || c == '8' ? 8 : c == '3' || c == '6' || c == '0' ? 1 : 0;
      char l = char.ToLowerInvariant(c);
      if (l >= 'a' && l <= 'z') return l == 'l' ? 8 : l == 'm' || l == 'n' || l == 'b' || l == 'p' || l == 'k' || l == 't' || l == 'g' || l == 'c' ? 1 : 0;
    }
    return 0;
  }

  public static string PickJosa(string prefix, string kind) {
    int f = Final(prefix);
    switch (kind) {
      case "은": return f > 0 ? "은" : "는";
      case "이": return f > 0 ? "이" : "가";
      case "을": return f > 0 ? "을" : "를";
      case "과": case "와": return f > 0 ? "과" : "와";
      case "로": return f > 0 && f != 8 ? "으로" : "로";
      case "이다": return f > 0 ? "이" : "";
      case "아": return f > 0 ? "아" : "야";
      case "여": return f > 0 ? "이여" : "여";
      default: return "";
    }
  }

  static readonly Regex JosaMarker = new Regex(@"을\(를\)|를\(을\)|은\(는\)|는\(은\)|이\(가\)|가\(이\)|과\(와\)|와\(과\)|\(으\)로|\(이\)");
  public static string ResolveJosa(string text) {
    if (string.IsNullOrEmpty(text) || text.IndexOf('(') < 0) return text;
    var sb = new StringBuilder(text.Length);
    int pos = 0;
    foreach (Match m in JosaMarker.Matches(text)) {
      sb.Append(text, pos, m.Index - pos);
      string kind;
      switch (m.Value[0]) {
        case '을': case '를': kind = "을"; break;
        case '은': case '는': kind = "은"; break;
        case '이': case '가': kind = "이"; break;
        case '과': case '와': kind = "과"; break;
        default: kind = m.Value == "(으)로" ? "로" : "이다"; break;
      }
      sb.Append(PickJosa(sb.ToString(), kind));
      pos = m.Index + m.Length;
    }
    sb.Append(text, pos, text.Length - pos);
    return sb.ToString();
  }

  public static string EscapeField(string f) {
    if (string.IsNullOrEmpty(f) || IsIdea(f)) return f ?? "";
    return f.Replace("%", "%25").Replace("|", "%7C").Replace("⟦", "%5B").Replace("⟧", "%5D");
  }

  public static string Make(string type, string x, string y = null) {
    return "⟦" + type + "|" + EscapeField(x) + (y == null ? "" : "|" + EscapeField(y)) + "⟧";
  }

  public static bool IsIdea(string s) => !string.IsNullOrEmpty(s) && s[0] == '⟦' && s[s.Length - 1] == '⟧';

  public static string WordType(string word) {
    if (string.IsNullOrEmpty(word)) return "사물";
    if (Words.TryGetValue(word, out var row)) return row[1];
    if (word.EndsWith("자들", StringComparison.Ordinal) || word.EndsWith("이들", StringComparison.Ordinal) || word.EndsWith("사람들", StringComparison.Ordinal)) return "집단";
    return "사물";
  }

  public static string[] Parse(string s) {
    int depth = 0, start = 1;
    var parts = new List<string>();
    for (int i = 1; i < s.Length; i++) {
      if (s[i] == '⟦') depth++;
      else if (s[i] == '⟧') depth--;
      if (depth < 0 || (depth == 0 && s[i] == '|')) {
        string part = s.Substring(start, i - start);
        parts.Add(IsIdea(part) ? part : part.Replace("%7C", "|").Replace("%5B", "⟦").Replace("%5D", "⟧").Replace("%25", "%"));
        start = i + 1;
      }
    }
    return parts.ToArray();
  }

  public static string Type(string s) => IsIdea(s) ? Parse(s)[0] : WordType(s);

  public static bool IsPersonType(string s) {
    string t = Type(s);
    return t == "사람" || t == "집단" || t == "박해자" || t == "땅반대" || t == "모독자" || t == "해치는자";
  }

  public static string Root(string s) {
    if (string.IsNullOrEmpty(s)) return s;
    if (!IsIdea(s)) return s;
    var p = Parse(s);
    if (p.Length < 2) return s;
    switch (p[0]) {
      case "박해탈출": return "해방";
      case "전도": return "복음";
      case "묵상": return "묵상";
      case "자리찾기": return "자리";
      case "땅찾기": return p.Length > 2 ? Root(p[2]) : Root(p[1]);
      case "기예": case "오용": case "불경": return p.Length > 2 ? p[2] : Root(p[1]);
      case "슬러그": return p.Length > 2 ? Root(p[2]) : s;
      default: return Root(p[1]);
    }
  }

  public static string Say(string s, string role = "이름") {
    if (string.IsNullOrEmpty(s)) return s;
    // 전설 생물 후처리 전 슬러그는 표식을 달아 두었다가 PostProcessEvent에서 푼다.
    if (!s.StartsWith("⟦슬러그|", StringComparison.Ordinal) &&
        (s.Contains("%Worships.LegendaryCreature") || s.Contains("%Despises.LegendaryCreature")))
      return "⟦슬러그|" + role + "|" + s + "⟧";

    var p = IsIdea(s) ? Parse(s) : new[] { WordType(s), s };
    if (p.Length < 2) return s;
    if (p[0] == "슬러그") return p.Length > 2 ? Say(p[2], p[1]) : s;
    if (!Ideas.TryGetValue(p[0], out var row)) return s;
    int col = Array.IndexOf(Roles, role);
    if (col < 0) col = 0;

    string x = p[1], y = p.Length > 2 ? p[2] : "";
    if (p[0] == "오용" && y == "왜곡") y = "악용";
    string Name(string v) {
      if (IsIdea(v)) return Say(v, "이름");
      return Words.TryGetValue(v, out var w) && w[1] != "행동" ? w[2] : v;
    }

    string tpl = row[col];
    if (p[0] == "땅반대" && Name(x) == Name(y))
      tpl = tpl.Replace("{1}에도 {0}에도", "{0}에").Replace("{1}과(와) {0}에 모두", "{0}에");

    string result = Regex.Replace(tpl, @"\{([^{}]+)\}", m => {
      string k = m.Groups[1].Value;
      switch (k) {
        case "0": return Name(x);
        case "1": return Name(y);
        case "법": return SkillWay(x);
        case "기예": return SkillName(x, y);
        case "자리": return SiteActivity(IsIdea(x) ? Parse(x)[1] : x);
        default: return VerbForm(x, k);
      }
    });
    return ResolveJosa(result);
  }

  static readonly Regex SlugPat = new Regex(@"⟦슬러그\|([^|⟦⟧]+)\|((?:⟦[^⟦⟧]*⟧|[^⟦⟧])+)⟧(은|는|이|가|을|를|과|와|으로|로)?");
  public static string ResolveSlugs(string text) {
    if (string.IsNullOrEmpty(text) || text.IndexOf("⟦슬러그|", StringComparison.Ordinal) < 0) return Fallback(text);
    string r = SlugPat.Replace(text, m => {
      string role = m.Groups[1].Value, inner = m.Groups[2].Value, josa = m.Groups[3].Value;
      string val = Say(inner, role);
      if (josa.Length == 0) return val;
      string kind = josa == "은" || josa == "는" ? "은" : josa == "이" || josa == "가" ? "이" :
        josa == "을" || josa == "를" ? "을" : josa == "과" || josa == "와" ? "과" : "로";
      return val + PickJosa(val, kind);
    });
    return Fallback(r);
  }

  public static string Fallback(string text, bool keepSlug = false) {
    if (string.IsNullOrEmpty(text) || text.IndexOf('⟦') < 0) return text;
    int start = -1, depth = 0;
    for (int i = 0; i < text.Length; i++) {
      if (text[i] == '⟦' && depth++ == 0) start = i;
      else if (text[i] == '⟧' && depth > 0 && --depth == 0) {
        string tok = text.Substring(start, i - start + 1);
        if (keepSlug && tok.StartsWith("⟦슬러그|", StringComparison.Ordinal)) continue;
        string val = Say(tok, "이름");
        if (val == tok) val = tok.Trim('⟦', '⟧');
        text = text.Substring(0, start) + val + text.Substring(i + 1);
        i = start + val.Length - 1;
      }
    }
    return text;
  }

  // 동사 활용 (ㄹ·ㅂ·ㄷ·ㅅ·ㅡ·르·하 불규칙)
  static string LinkStem(string stem) {
    string head = stem.Substring(0, stem.Length - 1);
    char last = stem[stem.Length - 1];
    int hv = head.Length > 0 ? (head[head.Length - 1] - '가') / 28 % 21 : -1;
    bool bright = hv == 0 || hv == 8;
    if (stem.EndsWith("돕")) return head + "도와";
    if (stem.EndsWith("묻") && stem.Contains("길을")) return head + "물어";
    if (stem.EndsWith("모르") || stem.EndsWith("오르") || stem.EndsWith("부르"))
      return head.Substring(0, head.Length - 1) + (char)(head[head.Length - 1] + 8) + (bright ? "라" : "러");
    if (stem.EndsWith("우러르")) return head + "러";
    if (last == '긋') return head + "그어";
    if (last == '붓') return head + "부어";
    if (last == '쬐') return head + "쬐어";
    if (last == '푸') return head + "퍼";
    if (last == '하') return head + "해";
    if (last == '눕' || last == '줍') return head + (last == '눕' ? "누워" : "주워");
    if (last == '걷' || last == '듣') return head + (last == '걷' ? "걸어" : "들어");
    if (last == '짓' || last == '잇') return head + (last == '짓' ? "지어" : "이어");
    int vowel = (last - '가') / 28 % 21;
    if ((last - '가') % 28 == 0) {
      if (vowel == 0 || vowel == 1 || vowel == 4 || vowel == 5 || vowel == 11) return stem;
      if (vowel == 18) return head + (char)(last + ((bright ? 0 : 4) - 18) * 28);
      if (vowel == 8 || vowel == 13 || vowel == 20) return head + (char)(last + (vowel == 20 ? -14 : 1) * 28);
    }
    return stem + (vowel == 0 || vowel == 8 ? "아" : "어");
  }

  public static string VerbForm(string phrase, string form) {
    if (string.IsNullOrEmpty(phrase)) return phrase;
    string stem = Words.TryGetValue(phrase, out var w) && w[1] == "행동" ? w[2] : null;
    if (stem == null && phrase.EndsWith("기", StringComparison.Ordinal) && phrase.Length >= 2)
      stem = phrase.Substring(0, phrase.Length - 1);
    if (stem == null || stem.Length == 0 || stem[stem.Length - 1] < '가' || stem[stem.Length - 1] > '힣') {
      switch (form) {
        case "다가": return ResolveJosa(phrase + "을(를) 보고");
        case "연결": return ResolveJosa(phrase + "(으)로");
        case "가르침": return ResolveJosa(phrase + "을(를) 받들자는");
        case "며": case "맞이": return ResolveJosa(phrase + "을(를) 보며");
        case "자리": return phrase + "에 꼭 맞는";
        default: return phrase;
      }
    }
    string head = stem.Substring(0, stem.Length - 1);
    char last = stem[stem.Length - 1];
    int fin = (last - '가') % 28;
    string rel = fin == 8 ? head + (char)(last - 8) + "는" : stem + "는";
    string conn;
    switch (last) {
      case '눕': conn = head + "누우"; break;
      case '돕': conn = head + "도우"; break;
      case '줍': conn = head + "주우"; break;
      case '걷': conn = head + "걸으"; break;
      case '듣': conn = head + "들으"; break;
      case '짓': conn = head + "지으"; break;
      case '잇': conn = head + "이으"; break;
      case '긋': conn = head + "그으"; break;
      case '붓': conn = head + "부으"; break;
      default: conn = (fin == 0 || fin == 8) ? stem : stem + "으"; break;
    }
    switch (form) {
      case "명사": return phrase == "사냥과 채집하기" || phrase == "사냥과 채집" ? "사냥과 채집" : stem == phrase + "하" ? phrase : rel + " 일";
      case "기": return stem + "기";
      case "다가": return stem + "다가";
      case "며": return conn + "며";
      case "면": return conn + "면";
      case "조건": return conn + "려면";
      case "연결": return LinkStem(stem);
      case "관형": return rel;
      case "다고": return ((fin == 0 || fin == 8) ? head + (char)(last - fin + 4) : stem + "는") + "다고";
      case "청유": return stem + "자";
      case "까닭": return rel + "다는 이유로";
      case "가르침": return stem + "자는";
      case "결과": return stem + "게 된다";
      case "금지": return stem + "지 마라";
      case "명령": return LinkStem(stem) + "라";
      case "맞이": {
        string link = LinkStem(stem);
        if (link.EndsWith("앉아 있어", StringComparison.Ordinal)) return link.Substring(0, link.Length - 3);
        if (phrase.EndsWith("앉기", StringComparison.Ordinal) || phrase.EndsWith("눕기", StringComparison.Ordinal) || phrase.EndsWith("파묻히기", StringComparison.Ordinal)) return link;
        return conn + "며";
      }
      case "자리": return SiteActivity(phrase);
      default: return rel;
    }
  }

  public static string SiteActivity(string phrase) {
    if (phrase == "사냥과 채집하기" || phrase == "사냥과 채집") return "사냥과 채집에 꼭 맞는";
    if (phrase == "둥지 틀기") return "둥지 틀기 좋은";
    return WordType(phrase) == "행동" ? VerbForm(phrase, "기") + " 좋은" : phrase + "에 꼭 맞는";
  }

  /// 술탄 습관("거울을 들여다보는 일" 등)을 자리별 동사형으로 바꾼다.
  public static string PracticeForm(string phrase, string form) {
    if (string.IsNullOrEmpty(phrase)) return phrase;
    if (form == "명사") return phrase;
    string stem = null;
    if (phrase.EndsWith("는 일", StringComparison.Ordinal)) {
      string pre = phrase.Substring(0, phrase.Length - 3);
      if (pre.Length > 0) {
        char c = pre[pre.Length - 1];
        if (c == '부' && pre.EndsWith("유리를 부")) stem = pre.Substring(0, pre.Length - 1) + "불";
        else if (c == '도' && (pre.EndsWith("떠도") || pre.EndsWith("맴도"))) stem = pre.Substring(0, pre.Length - 1) + "돌";
        else if (c == '만' || c == '여' || c == '거' || c == '파' || c == '사' || c == '노' || c == '우' || c == '부') {
          if (pre.EndsWith("만드")) stem = pre.Substring(0, pre.Length - 1) + "들";
          else if (pre.EndsWith("여")) stem = pre.Substring(0, pre.Length - 1) + "열";
          else if (pre.EndsWith("거")) stem = pre.Substring(0, pre.Length - 1) + "걸";
          else if (pre.EndsWith("파")) stem = pre.Substring(0, pre.Length - 1) + "팔";
          else if (pre.EndsWith("사")) stem = pre.Substring(0, pre.Length - 1) + "살";
          else if (pre.EndsWith("노")) stem = pre.Substring(0, pre.Length - 1) + "놀";
          else if (pre.EndsWith("우")) stem = pre.Substring(0, pre.Length - 1) + "울";
          else stem = pre;
        } else stem = pre;
      }
    } else if (phrase.EndsWith("기", StringComparison.Ordinal) && phrase.Length >= 2) {
      stem = phrase.Substring(0, phrase.Length - 1);
    }
    if (string.IsNullOrEmpty(stem)) return form == "며" ? ResolveJosa(phrase + "(으)로") : phrase;
    char last = stem[stem.Length - 1];
    if (last < '가' || last > '힣') return phrase;
    string head = stem.Substring(0, stem.Length - 1);
    int fin = (last - '가') % 28;
    if (form == "는") return phrase.EndsWith("는 일", StringComparison.Ordinal) ? phrase.Substring(0, phrase.Length - 2) : (fin == 8 ? head + (char)(last - 8) + "는" : stem + "는");
    if (form == "기") return stem + "기";
    if (form == "다가") return stem + "다가";
    if (form == "금지") return stem + "지 마라";
    if (form == "명령") return LinkStem(stem) + "라";
    if (form == "며") {
      switch (last) {
        case '듣': return head + "들으며";
        case '잇': return head + "이으며";
        case '짓': return head + "지으며";
        case '걷': return head + "걸으며";
        case '눕': return head + "누우며";
        case '돕': return head + "도우며";
        case '줍': return head + "주우며";
        case '긋': return head + "그으며";
        case '붓': return head + "부으며";
        default: return (fin == 0 || fin == 8 ? stem : stem + "으") + "며";
      }
    }
    return phrase;
  }

  public static string TraitForm(string word, bool person, string mode) {
    if (string.IsNullOrEmpty(word)) return word;
    if (person && Words.TryGetValue(word, out var entry) && entry.Length >= 6) {
      if (mode == "이다") return entry[3];
      if (mode == "어떤지") return entry[4];
      if (mode == "관형") return entry[5];
    }
    if (ThingTraits.TryGetValue(word, out var tr)) {
      if (mode == "이다") return tr[0];
      if (mode == "어떤지") return tr[1];
    }
    if (Words.TryGetValue(word, out var e2) && e2.Length >= 6) {
      if (mode == "이다") return e2[3];
      if (mode == "어떤지") return e2[4];
      if (mode == "관형") return e2[5];
    }
    return word;
  }

  public static string SkillWay(string skill) {
    string action = SkillAction(skill);
    return action != null ? action + " 법" : skill.EndsWith("술", StringComparison.Ordinal) ? skill : skill + " 기술";
  }

  public static string SkillName(string skill, string use) {
    if (use != "기예") return SkillWay(skill);
    string action = SkillAction(skill);
    return action != null ? action + " 기예" : skill + "의 기예";
  }

  static string SkillAction(string skill) {
    if (string.IsNullOrEmpty(skill)) return null;
    if (skill.EndsWith(" 길 찾기", StringComparison.Ordinal))
      return skill.Substring(0, skill.Length - 5) + "에서 길을 찾는";
    switch (skill) {
      case "구르기": return "구르는";
      case "걸어 끌기": return "걸어 끄는";
      case "향신료 다루기": return "향신료를 다루는";
      case "악천후 견디기": return "악천후를 견디는";
      case "총을 좌우로 휩쓸기": return "총을 좌우로 휩쓰는";
      case "찌르기": return "찌르는";
      case "짧게 찌르기": return "짧게 찌르는";
      case "급소 찌르기": return "급소를 찌르는";
      case "사기 북돋우기": return "사기를 북돋우는";
      case "총으로 무장 해제하기": return "총으로 상대의 무장을 해제하는";
      case "탄창 비우기": return "탄창을 비우는";
      case "방패 치기": return "방패로 치는";
      case "방패로 벽 세우기": return "방패로 벽을 세우는";
      case "능숙한 막기": return "능숙하게 막는";
      case "재빠른 막기": return "재빨리 막는";
      case "발목 베기": return "발목을 베는";
      case "중화기": return null;
      default: return skill.EndsWith("기", StringComparison.Ordinal) ? skill.Substring(0, skill.Length - 1) + "는" : null;
    }
  }

  public static string Titled(string name) {
    if (string.IsNullOrEmpty(name)) return name;
    int comma = name.IndexOf(", ", StringComparison.Ordinal);
    if (comma < 0) return name;
    int start = name.StartsWith("{{", StringComparison.Ordinal) ? name.IndexOf('|') + 1 : 0;
    int end = start > 0 && name.EndsWith("}}", StringComparison.Ordinal) ? name.Length - 2 : name.Length;
    if (start > comma || (start > 0 && name.IndexOf("}}", StringComparison.Ordinal) != end)) return name;
    return name.Substring(0, start) + name.Substring(comma + 2, end - comma - 2) + " " + name.Substring(start, comma - start) + name.Substring(end);
  }
}
}
