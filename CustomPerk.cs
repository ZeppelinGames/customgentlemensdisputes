using Game;

namespace customgentlemensdisputes;

public abstract class CustomPerk : Perk {
    public virtual string displayTitle => "Custom Perk";
    public virtual string displayDesc => "Perk Description";
    public virtual string perkIconKey => "trap";

    public string displayTitleKey => $"{this.GetType().Name}_Title";
    public string displayDescKey => $"{this.GetType().Name}_Desc";

    public virtual void OnEnable() {
        this.name = displayTitle;
    }
}
