using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Configuración y configuración inicial de los coches
    /// </summary>
    public static class CarSetup
    {
        /// <summary>
        /// Asegura que el coche tenga todos los componentes de física necesarios
        /// </summary>
        /// <param name="car">El objeto del coche a configurar</param>
        public static void EnsurePhysics(GameObject car)
        {
            if (car == null) return;

            // 1. Rigidbody
            var rb = car.GetComponent<Rigidbody>();
            if (rb == null) rb = car.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.maxDepenetrationVelocity = 4f;
            rb.mass = 1500f;
            rb.centerOfMass = new Vector3(0f, -0.5f, 0f);

            // 2. Collider principal
            bool hasCollider = false;
            foreach (var c in car.GetComponentsInChildren<Collider>(true))
            {
                if (c != null && !c.isTrigger) { hasCollider = true; break; }
            }
            if (!hasCollider)
            {
                Bounds b;
                if (!LocalBounds(car, out b))
                    b = new Bounds(new Vector3(0f, 0.62f, 0f), new Vector3(1.9f, 1.3f, 4.4f));

                var box = car.AddComponent<BoxCollider>();
                box.center = new Vector3(b.center.x, b.center.y, b.center.z);
                box.size = new Vector3(
                    Mathf.Max(1.45f, b.size.x * 0.96f),
                    b.size.y * 0.96f,
                    b.size.z * 0.96f);
            }

            // 3. WheelColliders (crítico para que el coche se mueva)
            AddWheelColliders(car);

            // 4. ArcadeCarController
            var controller = car.GetComponent<ArcadeCarController>();
            if (controller == null) controller = car.AddComponent<ArcadeCarController>();

            // Configurar parámetros por defecto si no están establecidos
            if (controller.maxEngineRPM == 0f) controller.maxEngineRPM = 6500f;
            if (controller.idleRPM == 0f) controller.idleRPM = 800f;
            if (controller.motorTorque == 0f) controller.motorTorque = 400f;
            if (controller.brakeTorque == 0f) controller.brakeTorque = 300f;
            if (controller.handbrakeTorque == 0f) controller.handbrakeTorque = 200f;

            // Configurar suspensión en todos los WheelColliders
            WheelCollider[] wheels = car.GetComponentsInChildren<WheelCollider>();
            foreach (WheelCollider wc in wheels)
            {
                if (wc.suspensionSpring.spring == 0f)
                    wc.suspensionSpring = new SpringConfig { spring = 15000f, damping = 1000f };
                if (wc.forwardFriction.stiffness == 0f)
                    wc.forwardFriction = new WheelFrictionCurve { stiffness = 10000f, slope = 0.6f };
                if (wc.sidewaysFriction.stiffness == 0f)
                    wc.sidewaysFriction = new WheelFrictionCurve { stiffness = 10000f, slope = 0.6f };
            }

            Debug.Log($"[CarSetup] Physics ensured for {car.name}");
        }

        /// <summary>
        /// Agrega WheelColliders si el coche no tiene suficientes
        /// </summary>
        private static void AddWheelColliders(GameObject car)
        {
            // Contar WheelColliders existentes
            int existingCount = 0;
            foreach (Transform t in car.transform)
            {
                if (t.GetComponent<WheelCollider>() != null) existingCount++;
            }
            
            // necesitamos 4 ruedas (delantera izquierda, delantera derecha, trasera izquierda, trasera derecha)
            while (existingCount < 4)
            {
                existingCount++;
                // Crear objeto de rueda
                GameObject wheelObj = new GameObject($"Wheel{existingCount}");
                wheelObj.transform.SetParent(car.transform);
                
                // Posicionar rueda según índice
                float xPos = (existingCount <= 2) ? -1.2f : 1.2f; // Izquierda/derecha
                float zPos = (existingCount <= 2) ? -1.5f : 1.5f; // Delantera/trasera
                float yPos = 0.8f; // Altura del suelo
                
                wheelObj.transform.localPosition = new Vector3(xPos, yPos, zPos);
                
                // Agregar WheelCollider
                WheelCollider wc = wheelObj.AddComponent<WheelCollider>();
                wc.radius = 0.35f;
                wc.mass = 25f;
                
                // Configuración de suspensión
                wc.suspensionSpring = new SpringConfig { spring = 15000f, damping = 1000f };
                wc.forwardFriction = new WheelFrictionCurve { stiffness = 10000f, slope = 0.6f };
                wc.sidewaysFriction = new WheelFrictionCurve { stiffness = 10000f, slope = 0.6f };
                
                Debug.Log($"[CarSetup] Added WheelCollider {existingCount} to {car.name}");
            }
        }

        /// <summary>
        /// Obtiene los límites locales del objeto
        /// </summary>
        private static bool LocalBounds(GameObject obj, out Bounds resultBounds)
        {
            resultBounds = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            
            // Collect from renderer bounds
            Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in renderers)
            {
                if (first)
                {
                    resultBounds = r.bounds;
                    first = false;
                }
                else
                {
                    resultBounds.Encapsulate(r.bounds);
                }
            }
            
            // Collect from collider bounds
            Collider[] colliders = obj.GetComponentsInChildren<Collider>(true);
            foreach (Collider c in colliders)
            {
                if (first)
                {
                    resultBounds = c.bounds;
                    first = false;
                }
                else
                {
                    resultBounds.Encapsulate(c.bounds);
                }
            }
            
            return !first;
        }
    }
}
