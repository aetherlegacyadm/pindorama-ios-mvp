using Pindorama.World;
using UnityEngine;

namespace Pindorama.Gameplay
{
    // A neutral travel outfit keeps the native character data untouched.
    internal sealed class ScoutView
    {
        private readonly Transform root, leftArm, rightArm, leftLeg, rightLeg;
        private readonly Material cloak, leather, gold;
        private bool walking, jumping;

        public ScoutView(Transform parent, Color color)
        {
            root = Joint(parent, "Scout", Vector3.zero);
            cloak = Part(root, "Tunic", new Vector3(0,1,0), new Vector3(.51f,.62f,.34f), color);
            leather = Part(root, "Visor", new Vector3(0,1.54f,.08f), new Vector3(.38f,.30f,.36f), new Color(.12f,.09f,.11f));
            gold = Part(root, "Sash", new Vector3(0,.91f,0), new Vector3(.54f,.085f,.37f), new Color(.97f,.63f,.16f));
            Part(root, "Hood", new Vector3(0,1.58f,-.03f), new Vector3(.49f,.46f,.47f), cloak);
            Part(root, "Scarf", new Vector3(0,1.34f,0), new Vector3(.59f,.14f,.42f), gold);
            Part(root, "Pack", new Vector3(0,1.1f,-.23f), new Vector3(.39f,.42f,.19f), leather);
            Part(root, "Buckle", new Vector3(0,1.14f,-.33f), new Vector3(.09f,.09f,.03f), gold);
            leftArm = Limb(-1, true);
            rightArm = Limb(1, true);
            leftLeg = Limb(-1, false);
            rightLeg = Limb(1, false);
            Part(rightArm, "Grip", new Vector3(0,-.56f,.04f), new Vector3(.09f,.09f,.39f), leather);
            Part(rightArm, "Guard", new Vector3(0,-.56f,.22f), new Vector3(.33f,.08f,.08f), gold);
            Part(rightArm, "Blade", new Vector3(0,-.56f,.57f), new Vector3(.12f,.055f,.65f), gold);
        }

        private Transform Limb(int side, bool arm)
        {
            var joint = Joint(root, arm ? "Shoulder" : "Hip", new Vector3(side * (arm ? .34f : .14f), arm ? 1.25f : .74f, 0));
            Part(joint, "Limb", new Vector3(0,-.24f,0), new Vector3(.17f,.5f,.2f), arm ? cloak : leather);
            Part(joint, arm ? "Glove" : "Boot", new Vector3(0,arm ? -.54f : -.6f,.035f),
                new Vector3(.20f,arm ? .19f : .26f,.27f), leather);
            return joint;
        }

        private static Transform Joint(Transform parent, string name, Vector3 at)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = at;
            return joint;
        }

        private static Material Part(Transform parent, string name, Vector3 at, Vector3 size, Color color)
        {
            var renderer = Part(parent, name, at, size, null);
            return Map0GroundBuilder.ApplyColorMaterial(renderer, color);
        }

        private static Renderer Part(Transform parent, string name, Vector3 at, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            // Concrete references keep Unity's primitive colliders in stripped iOS builds.
            var collider = part.GetComponent<BoxCollider>();
            if (collider != null)
            {
                collider.enabled = false;
                Object.Destroy(collider);
            }
            part.transform.SetParent(parent, false);
            part.transform.localPosition = at;
            part.transform.localScale = size;
            var renderer = part.GetComponent<Renderer>();
            if (material != null) renderer.sharedMaterial = material;
            return renderer;
        }

        public void Pose(bool moving, bool crouch, bool air, bool mounted)
        {
            walking = moving && !mounted;
            jumping = air;
            root.localScale = new Vector3(1, crouch ? .74f : 1f, 1);
            root.localPosition = mounted ? Vector3.up * .85f : Vector3.zero;
        }

        public void Animate(float now, float swingUntil)
        {
            var stride = jumping ? 24f : walking ? 31f * Mathf.Sin(now * 11) : 0;
            var strike = Mathf.Sin(Mathf.Clamp01((swingUntil - now) / .32f) * Mathf.PI);
            leftLeg.localRotation = Quaternion.Euler(stride, 0, 0);
            rightLeg.localRotation = Quaternion.Euler(-stride, 0, 0);
            leftArm.localRotation = Quaternion.Euler(-stride, 0, -8);
            rightArm.localRotation = Quaternion.Euler(stride - 85 * strike, -50 * strike, 10);
            root.localRotation = Quaternion.Euler(12 * strike, -26 * strike, 0);
        }

        public void Dispose()
        {
            Object.Destroy(cloak);
            Object.Destroy(leather);
            Object.Destroy(gold);
        }
    }
}
