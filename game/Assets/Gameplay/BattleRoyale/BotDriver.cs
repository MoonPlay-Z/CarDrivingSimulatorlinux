using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// BotDriver: en modo Battle Royale, los bots sin objetivo de combate
    /// siguen una ruta A* sobre el grafo vial hacia el jugador (se aproximan
    /// al mismo objetivo que el usuario). Se aplica anti-atasco: el punto
    /// de la ruta solo se asigna cuando el bot está lejos de él.
    /// </summary>
    public class BotDriver : MonoBehaviour
    {
        public TrafficCar car;
        public float thinkInterval = 0.5f;
        float lastThink = -1f;
        Vector3 goal = Vector3.zero;

        void Update()
        {
            if (car == null || car.IsDead) return;
            var perception = GetComponent<BotPerception>();
            if (perception != null && perception.HasTarget) return; // va al objetivo de combate
            if (Time.time - lastThink < thinkInterval) return;
            lastThink = Time.time;

            var manager = TrafficManager.Active;
            if (manager == null) return;
            List<Vector3> points;
            List<int>[] links;
            manager.GetRoadGraph(out points, out links);
            if (points == null || points.Count == 0) return;

            if (goal.sqrMagnitude < 0.0001f)
            {
                var player = Object.FindFirstObjectByType<ArcadeCarController>();
                goal = player != null ? player.transform.position : car.transform.position;
            }

            var route = BotRoute.FindRoute(points, links, car.transform.position, goal, 400);
            if (route.Count < 2) return;
            Vector3 next = route[1];
            if (Vector3.Distance(car.transform.position, next) > 6f)
                car.SetDriveTarget(next);
        }
    }
}
