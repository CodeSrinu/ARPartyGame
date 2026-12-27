# Car model selection and intake

## Before downloading

Choose a model licensed for your intended game distribution and modifications. Check the actual license and any restrictions on source-file sharing, attribution and commercial use. Save the source URL, license text and purchase record. Real vehicle branding may require separate rights. Unity’s store FAQ explains standard and non-standard licenses. [Unity Asset Store FAQ](https://assetstore.unity.com/browse/eula-faq).

Look for a stylized RC or generic sports car with a modeled interior. Preview the driver’s view through the windshield. Look for a dashboard, steering wheel, seats, door interiors and roof pillars. An exterior-only model can work for AR but needs interior work for a convincing cockpit.

## Preferred source package

- FBX or a Blender source file with an FBX export, plus textures and material information.
- Separate body, four wheels and steering wheel where possible. Wheels should have pivots at their axles.
- A clear forward axis, sensible scale and a driver eye position. Record actual dimensions and choose a consistent Unity meter scale.
- A windshield that can be hidden or rendered simply in cockpit view. Check transparency from inside.
- Mobile-friendly materials, texture sizes and mesh detail. Request lower-detail meshes if available.

## Import review

1. Preserve the original download and license. Import into a dedicated asset folder and inspect mesh hierarchy, bounds, pivots and textures.
2. Make a prefab with an independent physics root and simple collider. Place the model below it with a documented orientation and scale.
3. Set a cockpit camera mount at the driver eye position. Check near-plane clipping, visibility, windshield and dashboard in motion.
4. Test external AR size and cockpit rendering separately. Profile on a target phone and reduce material count or mesh detail if needed.
5. Record the asset source, license, import settings, modifications and measured performance. Avoid committing licensed source files to a public repository.

The model’s detailed mesh should not be the driving collider. The cockpit camera renders virtual scenery; a plane scan alone cannot reproduce a photographic view of the room from the car.
