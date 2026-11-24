using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 밸런스 숫자 에셋(ScriptableObject). 기획자는 이 에셋만 고치면 된다.
    /// 만들기: Project 창 우클릭 → Create → Mosaic → Balance Config
    /// </summary>
    /// <remarks>
    /// 왜 BalanceSettings(Core)와 BalanceConfig(이것)로 나눴나:
    ///  - BalanceSettings = 숫자 묶음 그 자체. 일반 C# 클래스라 테스트에서 new로 바로 만든다.
    ///  - BalanceConfig = 그 숫자를 "에셋 파일"로 저장하기 위한 껍데기. ScriptableObject는 Unity 전용이라
    ///    Core에 두면 Core가 Unity 에셋 시스템에 묶인다.
    ///  껍데기 안에 [Serializable] 클래스를 필드로 넣으면 인스펙터에 BalanceSettings의 필드가 그대로 펼쳐진다.
    ///
    /// 주의: 플레이 모드에서 이 에셋 값을 바꾸면 에셋 파일에 그대로 저장된다(ScriptableObject 특성).
    /// GameSession은 같은 BalanceSettings 객체를 참조하므로, 플레이 중 수정이 바로 게임에 반영되기도 한다.
    /// </remarks>
    [CreateAssetMenu(menuName = "Mosaic/Balance Config", fileName = "BalanceConfig")]
    public sealed class BalanceConfig : ScriptableObject
    {
        [SerializeField] private BalanceSettings settings = new BalanceSettings();

        /// <summary>Core로 넘길 숫자 묶음. GameDatabase.Balance → GameSessionSetup.Balance로 전달된다.</summary>
        public BalanceSettings Settings => settings;
    }
}
