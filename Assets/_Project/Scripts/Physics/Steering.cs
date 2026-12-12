using UnityEngine;

// Oyuncu ve kartoplarının ortak hareket modeli (docs/plan-simulasyon.html'deki applyForce).
public static class Steering
{
    // İstenen yöne (want) göre ivme: gittiği yön boyunca hızlanma ya da fren,
    // hıza dik yönde dönüş. Dönüş hızı = lateral / hız olduğu için hızlandıkça daha geniş döner.
    public static Vector3 Acceleration(Vector3 flatVelocity, Vector3 want, float forward, float brake, float lateral)
    {
        if (flatVelocity.sqrMagnitude < 0.09f) return want * forward; // neredeyse duruyor

        Vector3 heading = flatVelocity.normalized;
        float along = Vector3.Dot(want, heading);
        Vector3 side = want - along * heading;

        return heading * (along * (along >= 0f ? forward : brake)) + side * lateral;
    }

    // Sürtünmesiz malzeme: ivmeler sadece koddan gelsin, zemin ve duvar sürtünmesi bozmasın.
    private static PhysicsMaterial frictionless;
    public static PhysicsMaterial Frictionless
    {
        get
        {
            if (frictionless == null)
            {
                frictionless = new PhysicsMaterial("Frictionless")
                {
                    dynamicFriction = 0f,
                    staticFriction = 0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum
                };
            }
            return frictionless;
        }
    }
}
