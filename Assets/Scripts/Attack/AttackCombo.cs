using System.Collections.Generic;

namespace Attack
{
    [System.Serializable]
    public class AttackCombo
    {
        public string name;
        public List<AttackSO> combo;
        public List<int> transitionTimes;

        public AttackSO CurrentComboInput(int comboCount)
        {
            if (combo == null || comboCount < 0 || comboCount >= combo.Count)
            {
                return null;
            }
            
            return combo[comboCount];
        }
    }
}
